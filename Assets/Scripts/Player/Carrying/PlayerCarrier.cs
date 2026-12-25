using Assets.Scripts.General;
using Assets.Scripts.Items;
using Assets.Scripts.Network;
using Assets.Scripts.Player.Animating;
using Assets.Scripts.Player.Controls;
using Assets.Scripts.Player.Movement;
using Fusion;
using UnityEngine;


namespace Assets.Scripts.Player.Carrying
{
    /// <summary>
    /// Руки гравця: хапання предметів за слотами, IK і вплив ваги на рух.
    ///
    /// Мережа: рішення (взяти/кинути) приймає лише StateAuthority (хост) у FixedUpdateNetwork
    /// за Interact із NetworkInputData. Синхронізуються HeldItemId + HeldSlot (швидкий доступ
    /// до "що я несу") і MoveIntent (напрямок руху для узгодження з напарником).
    /// Правда про зайнятість слотів живе в HoldableItemSync, тут лише індекс.
    ///
    /// Позу предмета виставляє сам предмет: носіїв може бути двоє, і поза залежить від обох.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PlayerCarrier : NetworkBehaviour, IMovementModifier
    {
        private const byte NO_SLOT = byte.MaxValue;

        // Ближче за цю відстань напрямок на напарника вироджується в шум: лишаємо поворот за рухом
        private const float FACE_MIN_SQR_DISTANCE = 0.01f;

        [Header("Pickup (host decision)")]
        [SerializeField] private RadiusQuery _pickupQuery;

        [Header("Holding (visuals on all clients)")]
        [Tooltip("The point on the character that the item slot's Pivot snaps to. " +
                 "Parent it to the model (not the physics root) so it moves along with the animation.")]
        [SerializeField] private Transform _holdPoint;
        [SerializeField] private HandIK _leftHand;
        [SerializeField] private HandIK _rightHand;

        [Header("Heavy item on the back")]
        [Tooltip("Whether this character can carry a heavy item alone. Differs per animal.")]
        [SerializeField] private bool _canLiftHeavyItems;

        [Tooltip("Attachment point on the back: the slot's Pivot snaps right here when the item " +
                 "is carried solo. Parent it to a spine bone so it rides along with the bend.")]
        [SerializeField] private Transform _backHoldPoint;

        [Tooltip("Torso bend under the weight on the back. Without it the item would just hang straight behind the back.")]
        [SerializeField] private SpineBend _spineBend;

        [Tooltip("Horizontal distance from the character root to the hold point. " +
                 "Needed in the simulation to keep carriers at the correct distance. " +
                 "Set as a number rather than taken from HoldPoint: that one is animated, " +
                 "and Fusion does not roll it back on resimulation.")]
        [SerializeField, Min(0f)] private float _holdReach = 0.4f;

        private GrabService _grabService;
        private readonly Vector2[] _intentBuffer = new Vector2[HoldableItem.MAX_SLOTS];

        private HoldableItemSync _heldSync;
        private HoldableItem _heldItem;
        private NetworkId _resolvedId;

        private NetworkId _visualItemId;
        private byte _visualSlot = NO_SLOT;
        private bool _visualSoloLift;

        [Networked] private NetworkId HeldItemId { get; set; }
        [Networked] private byte HeldSlot { get; set; }
        [Networked] private NetworkButtons ButtonsPrevious { get; set; }

        /// <summary>Напрямок руху цього носія за останній тік: його читає предмет, щоб узгодити групу.</summary>
        [Networked] public Vector2 MoveIntent { get; private set; }

        public Transform HoldPoint => _holdPoint;
        public bool IsCarrying => HeldItemId.IsValid;
        public bool CanLiftHeavyItems => _canLiftHeavyItems;


        private Collider[] _bodyColliders;

        /// <summary>
        /// Колайдери всього тіла гравця, з якими не має стикатися предмет у його руках.
        /// Збираються з усього мережевого об'єкта, а не з цього компонента: PlayerCarrier
        /// висить на дочірньому об'єкті, а капсула - на корені.
        /// </summary>
        public Collider[] BodyColliders =>
            _bodyColliders ??= System.Array.FindAll(Object.GetComponentsInChildren<Collider>(true), c => !c.isTrigger);


        /// <summary>
        /// До якої точки персонажа кріпиться предмет. Руки в обох випадках ідуть до тих самих
        /// грипів слота, відрізняється лише точка кріплення: спереду в руках або на спині.
        /// </summary>
        public Transform GetCarryPoint(bool useBack)
        {
            return useBack && _backHoldPoint != null ? _backHoldPoint : _holdPoint;
        }


        // Залежність можна підмінити ззовні (контейнер, тести); якщо не задана, береться за замовчуванням
        public void SetGrabService(GrabService grabService)
        {
            _grabService = grabService;
        }


        private void Awake()
        {
            _grabService ??= new GrabService();
        }


        // ---------- Рішення (тільки хост) ----------

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority)
                return;

            if (!GetInput(out NetworkInputData input))
                input = default;

            MoveIntent = Vector2.ClampMagnitude(input.MoveWorld, 1f);

            // "натиснуто цього тіку" = біт є зараз і не було в попередньому тіку
            NetworkButtons pressed = input.Buttons.GetPressed(ButtonsPrevious);
            ButtonsPrevious = input.Buttons;

            if (!pressed.IsSet(PlayerButton.Interact))
                return;

            if (IsCarrying)
                ReleaseHeld(Runner);
            else
                TryGrab();
        }


        private void TryGrab()
        {
            if (_holdPoint == null)
                return;

            if (!_grabService.TryFindFreeSlot(_pickupQuery, _holdPoint.position, out HoldableItem item, out int slot))
                return;

            if (!item.TryGetComponent(out HoldableItemSync sync))
                return;

            if (!sync.TryOccupy(slot, Object.Id))
                return;

            HeldItemId = sync.Object.Id;
            HeldSlot = (byte)slot;
        }


        private void ReleaseHeld(NetworkRunner runner)
        {
            if (HeldItemId.IsValid
                && runner.TryFindObject(HeldItemId, out NetworkObject itemObject)
                && TryFindSync(itemObject, out HoldableItemSync sync))
            {
                sync.Release(HeldSlot, Object.Id);
            }

            ClearHeld();
        }


        /// <summary>
        /// Викликає предмет, коли група розпалась (напарник відпустив важкий предмет).
        /// Слот у предметі на цей момент уже звільнений, тож назад ми його не чіпаємо.
        /// </summary>
        public void ForceRelease()
        {
            if (!Object.HasStateAuthority)
                return;

            ClearHeld();
        }


        private void ClearHeld()
        {
            HeldItemId = default;
            HeldSlot = NO_SLOT;
        }


        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            // гравець вийшов з предметом: хост його відпускає, інакше слот лишиться зайнятим назавжди
            if (hasState && Object.HasStateAuthority)
                ReleaseHeld(runner);
        }


        // ---------- Вплив на рух (усі, хто симулює) ----------

        public void Modify(ref PlayerInputFrame input, ref MovementOverrides overrides)
        {
            if (!TryResolveHeld())
                return;

            if (!_heldItem.AllowJumpWhileCarried)
                input.JumpPressed = false;

            overrides.SpeedMultiplier *= _heldItem.SpeedMultiplier;

            // Поодинці діє поводок: тягнути предмет можна тільки в межах довжини рук.
            // Удвох його замінює утримання відстані - воно жорсткіше й ловить ще й зближення
            if (_heldSync.HolderCount <= 1)
            {
                // Підняли лише за один край: дивимось на предмет, а не в бік руху.
                // Руки завжди спереду, тож гравець, що відвернувся б від предмета і пішов,
                // протягнув би його крізь власне тіло. Так він тягне задки, обличчям до вантажу
                if (_heldSync.TryGetPinPosition(out Vector3 pin))
                    overrides.FaceDirection = ResolveFaceDirection(pin);

                input.MoveWorld = ApplyTether(input.MoveWorld);
                return;
            }

            int others = _heldSync.CollectHolderIntents(_intentBuffer, HeldSlot);

            if (others > 0)
            {
                // вісь порожня, якщо хвати злилися в точку: тоді усереднюється весь вектор
                _heldSync.TryGetCarryAxis(HeldSlot, out Vector2 axis);

                input.MoveWorld = CarryMotionResolver.Resolve(
                    input.MoveWorld,
                    new System.ReadOnlySpan<Vector2>(_intentBuffer, 0, others),
                    axis,
                    out _);
            }

            // напарник потрібен і для повороту, і для відстані: шукаємо його один раз
            if (!_heldSync.TryGetOtherHoldersCenter(HeldSlot, out Vector3 partnerCenter))
                return;

            overrides.FaceDirection = ResolveFaceDirection(partnerCenter);
            input.MoveWorld = ApplySpanConstraint(input.MoveWorld, partnerCenter);
        }


        /// <summary>
        /// Куди дивитися, поки щось несеш, замість напрямку руху. Удвох - на напарника,
        /// поодинці за один край - на дальній кінець предмета.
        ///
        /// Поки предмет несуть удвох, персонаж дивиться на напарника, а не в бік руху:
        /// інакше носії можуть стати спиною до спини, грипи опиняються позаду плеча,
        /// і HandIK вивертає лікті, намагаючись до них дотягнутись.
        ///
        /// Ціль береться з кореня мережевого об'єкта носія, а не з його HoldPoint:
        /// HoldPoint - дитина моделі й рухається разом з анімацією, яку Fusion
        /// на пересимуляції не відкочує, тож у симуляції від неї був би недетермінізм.
        /// </summary>
        private Vector3 ResolveFaceDirection(Vector3 target)
        {
            Vector3 direction = target - Object.transform.position;
            direction.y = 0f;

            return direction.sqrMagnitude < FACE_MIN_SQR_DISTANCE ? Vector3.zero : direction;
        }


        /// <summary>
        /// Тримає носіїв на тій відстані, на якій стоять хвати предмета.
        ///
        /// CarryPoseSolver ставить предмет у середнє по обох точках тримання, тому щойно
        /// відстань між гравцями перестає збігатися з відстанню між хватами, предмет
        /// повисає в повітрі між ними. Наміри узгоджує CarryMotionResolver, але розійтись
        /// можна й фізикою - об'єкт на шляху, схил, поштовх, корекція лагу, - і проти цього
        /// намірів замало.
        ///
        /// Ловить обидва боки: і коли розтягнулись, і коли зійшлися занадто близько.
        /// У межах допуску не робить нічого, тож на звичайний рух не впливає.
        /// Корекцію застосовують обидва носії, тож зазор закривається вдвічі швидше.
        /// </summary>
        private Vector2 ApplySpanConstraint(Vector2 move, Vector3 partnerCenter)
        {
            if (!_heldSync.TryGetRequiredSpan(HeldSlot, out float span))
                return move;

            Vector3 offset = partnerCenter - Object.transform.position;
            offset.y = 0f;

            float distance = offset.magnitude;

            if (distance < 1e-4f)
                return move;

            // носії стоять не хватами, а корпусами: між ними ще по довжині рук з кожного боку
            float error = distance - (span + _holdReach * 2f);
            float tolerance = _heldItem.SpanTolerance;

            if (Mathf.Abs(error) <= tolerance)
                return move;

            Vector2 toward = new Vector2(offset.x, offset.z) / distance;

            // куди треба рухатись, щоб помилка зменшилась: далеко - назустріч, близько - від себе
            Vector2 fix = error > 0f ? toward : -toward;
            Vector2 worsen = -fix;

            // спершу прибираємо складову, що погіршує відстань, інакше корекція лише гасила б її
            float worsening = Vector2.Dot(move, worsen);

            if (worsening > 0f)
                move -= worsen * worsening;

            // на подвоєному допуску корекція виходить на повну силу
            float excess = Mathf.Abs(error) - tolerance;
            float strength = Mathf.Clamp01(excess / tolerance) * _heldItem.SpanCorrection;

            return Vector2.ClampMagnitude(move + fix * strength, 1f);
        }


        /// <summary>
        /// Поводок: якщо рука вже далі за TetherDistance від свого хвату, прибираємо з руху
        /// лише ту складову, що віддаляє далі. Вбік і назад до предмета йти можна,
        /// тож це відчувається як вага, а не як зламані клавіші.
        /// </summary>
        private Vector2 ApplyTether(Vector2 move)
        {
            // на спині міряємо від спини: від передньої точки грипи завжди були б "задалеко",
            // і поводок глушив би рух постійно
            bool soloLift = _heldSync.IsSoloLift;
            Transform carryPoint = GetCarryPoint(soloLift);

            if (move.sqrMagnitude < 1e-6f || carryPoint == null)
                return move;

            int poseSlot = _heldItem.GetPoseSlot(HeldSlot, soloLift);
            Vector3 offset = _heldItem.GetGripCenter(poseSlot) - carryPoint.position;
            offset.y = 0f;

            float distance = offset.magnitude;

            if (distance <= _heldItem.TetherDistance || distance < 1e-4f)
                return move;

            // напрямок "геть від предмета" у площині XZ
            Vector2 away = new Vector2(-offset.x, -offset.z) / distance;
            float outward = Vector2.Dot(move, away);

            return outward <= 0f ? move : move - away * outward;
        }


        // ---------- Візуал (усі клієнти) ----------

        private void LateUpdate()
        {
            if (Object == null || !Object.IsValid)
                return;

            NetworkId id = HeldItemId;

            if (!id.IsValid)
            {
                if (_visualItemId.IsValid)
                    ReleaseHands();

                return;
            }

            // предмет ще не з'явився на цьому клієнті: повторимо в наступному кадрі
            if (!TryResolveHeld())
                return;

            bool soloLift = _heldSync.IsSoloLift;

            // перезбираємось і коли предмет поїхав на спину: точка кріплення змінилась
            if (id.Equals(_visualItemId) && HeldSlot == _visualSlot && soloLift == _visualSoloLift)
                return;

            _visualItemId = id;
            _visualSlot = HeldSlot;
            _visualSoloLift = soloLift;

            int poseSlot = _heldItem.GetPoseSlot(HeldSlot, soloLift);

            _leftHand.Grab(_heldItem.GetLeftGrip(poseSlot));
            _rightHand.Grab(_heldItem.GetRightGrip(poseSlot));

            SetBend(soloLift ? _heldItem.BackCarryBend : 0f);
        }


        private void ReleaseHands()
        {
            _visualItemId = default;
            _visualSlot = NO_SLOT;
            _visualSoloLift = false;

            _leftHand.Release();
            _rightHand.Release();

            SetBend(0f);
        }


        // Нахил локальний, як і IK: він виводиться з мережевого стану, тож на всіх клієнтах однаковий
        private void SetBend(float amount)
        {
            if (_spineBend != null)
                _spineBend.SetBend(amount);
        }


        // Кеш "що я несу": перерішуємо лише коли змінився Id, а не щокадру
        private bool TryResolveHeld()
        {
            NetworkId id = HeldItemId;

            if (!id.IsValid)
            {
                _heldSync = null;
                _heldItem = null;
                _resolvedId = default;
                return false;
            }

            if (_heldSync != null && id.Equals(_resolvedId))
                return true;

            if (!Runner.TryFindObject(id, out NetworkObject itemObject)
                || !TryFindSync(itemObject, out _heldSync))
            {
                _heldSync = null;
                _heldItem = null;
                return false;
            }

            _heldItem = _heldSync.Item;
            _resolvedId = id;
            return _heldItem != null;
        }


        // Синхронізатор може бути не на корені з NetworkObject: шукаємо по піддереву.
        // Викликається лише коли змінився Id предмета, тож не щокадру
        private static bool TryFindSync(NetworkObject itemObject, out HoldableItemSync sync)
        {
            sync = itemObject.GetComponentInChildren<HoldableItemSync>(true);
            return sync != null;
        }
    }
}
