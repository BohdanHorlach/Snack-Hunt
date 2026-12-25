using Assets.Scripts.Player.Carrying;
using Fusion;
using System.Collections.Generic;
using Fusion.Addons.Physics;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Мережевий шар предмета. Єдине джерело правди: хто тримає який слот.
    /// Рішення (зайняти/відпустити) приймає хост, усі клієнти лише виводять із цього
    /// позу предмета й стан колайдерів, тож пізні гравці бачать правильну картину без RPC.
    ///
    /// Порядок виконання 150: після PlayerCarrier (100), який прив'язує руки до грипів,
    /// і до HandIK (200), який уже рахує розв'язок по виставленому предмету.
    /// </summary>
    [RequireComponent(typeof(HoldableItem))]
    [DefaultExecutionOrder(150)]
    public class HoldableItemSync : NetworkBehaviour, IHoldState
    {
        [SerializeField] private HoldableItem _item;

        [Tooltip("Optional. If set, the picked-up item's pose is applied through its Teleport, " +
                 "so the network snapshot captures it and the item does not snap back on release.")]
        [SerializeField] private NetworkRigidbody _networkRigidbody;

        // Id мережевого об'єкта носія в кожному слоті; default = слот вільний
        [Networked, Capacity(HoldableItem.MAX_SLOTS)]
        private NetworkArray<NetworkId> Holders { get; }

        // Важкий предмет несе один носій на спині. Прапорець ставиться в момент,
        // коли предмет беруть з нуля, і живе до повного відпускання
        [Networked] private NetworkBool SoloLift { get; set; }

        // Де лежить ще не піднятий кінець предмета під час часткового підйому.
        // Мережеве, щоб хост і клієнти рахували ту саму позу
        [Networked] private Vector3 PinPosition { get; set; }

        private readonly CarryAnchor[] _anchors = new CarryAnchor[HoldableItem.MAX_SLOTS];

        // Для кого востаннє виставлено ігнор зіткнень: перерахунок лише коли змінились тримачі
        private readonly NetworkId[] _ignoredFor = new NetworkId[HoldableItem.MAX_SLOTS];
        private readonly List<Collider> _bodyBuffer = new List<Collider>();

        // Кеш "Id мережевого об'єкта носія -> його PlayerCarrier": пошук по дереву робимо
        // раз на тримача, а не щокадру. Тримачів максимум MAX_SLOTS, тож кільцевого буфера вистачає.
        private readonly NetworkId[] _cachedHolderIds = new NetworkId[HoldableItem.MAX_SLOTS];
        private readonly PlayerCarrier[] _cachedCarriers = new PlayerCarrier[HoldableItem.MAX_SLOTS];
        private int _cacheCursor;

        public HoldableItem Item => _item;


        public int HolderCount
        {
            get
            {
                if (!IsStateReady)
                    return 0;

                int count = 0;

                for (int i = 0; i < _item.SlotCount; i++)
                    if (Holders[i].IsValid)
                        count++;

                return count;
            }
        }

        public bool IsLifted
        {
            get
            {
                int count = HolderCount;
                return count > 0 && count >= EffectiveRequiredHolders;
            }
        }

        /// <summary>Важкий предмет на спині одного носія: рук менше за RequiredHolders, але він це вміє.</summary>
        public bool IsSoloLift => IsStateReady && SoloLift && HolderCount > 0;

        // Скільки рук насправді треба цього разу: носій, який уміє тягати важке, обходиться одним слотом
        private int EffectiveRequiredHolders => IsStateReady && SoloLift ? 1 : _item.RequiredHolders;

        /// <summary>Хтось уже вчепився, але рук ще не вистачає: один кінець у руках, другий лежить.</summary>
        public bool IsPartiallyLifted
        {
            get
            {
                int count = HolderCount;
                return count > 0 && count < EffectiveRequiredHolders;
            }
        }

        public bool HasFreeSlot
        {
            get
            {
                if (!IsStateReady)
                    return false;

                // предмет уже на чиїйсь спині: другий кінець нікому не віддаємо,
                // інакше вийшов би носій, прикутий до чужого рюкзака
                if (SoloLift)
                    return false;

                for (int i = 0; i < _item.SlotCount; i++)
                    if (!Holders[i].IsValid)
                        return true;

                return false;
            }
        }

        // [Networked]-властивості доступні лише після Spawned
        private bool IsStateReady => Object != null && Object.IsValid;


        private void Reset()
        {
            _item = GetComponent<HoldableItem>();
            _networkRigidbody = GetComponent<NetworkRigidbody>();
        }


        private void Awake()
        {
            if (_item == null)
                _item = GetComponent<HoldableItem>();

            if (_networkRigidbody == null)
                _networkRigidbody = GetComponent<NetworkRigidbody>();

            // прив'язуємо ще до спавна: пошук предметів фільтрує по HasFreeSlot
            _item.BindHoldState(this);
        }


        public bool IsSlotFree(int slot)
        {
            return IsStateReady && _item.IsValidSlot(slot) && !Holders[slot].IsValid;
        }


        // ---------- Рішення (тільки хост) ----------

        public bool TryOccupy(int slot, NetworkId holder)
        {
            if (!Object.HasStateAuthority || !holder.IsValid || !IsSlotFree(slot))
                return false;

            bool wasEmpty = HolderCount == 0;
            Holders.Set(slot, holder);

            if (wasEmpty)
            {
                SoloLift = ResolveSoloLift(holder);

                // перший тримач важкого предмета: запам'ятовуємо, де лишився лежати вільний кінець
                int freeSlot = FirstFreeSlot();
                PinPosition = freeSlot >= 0
                    ? _item.GetPivotWorldPosition(freeSlot)
                    : _item.GetPivotWorldPosition(slot);
            }

            _item.SetCarriedPhysics(HolderCount > 0);

            // одразу, а не в LateUpdate: фізика цього ж тіку інакше встигла б штовхнути носія
            SyncIgnoredBodies();
            return true;
        }


        public void Release(int slot, NetworkId holder)
        {
            if (!Object.HasStateAuthority || !_item.IsValidSlot(slot))
                return;

            if (!Holders[slot].Equals(holder))
                return;

            Holders.Set(slot, default);

            if (HolderCount == 0)
                SoloLift = false;

            // важкий предмет без потрібної кількості рук падає цілком, а не висить на одному
            if (HolderCount > 0 && !IsLifted)
            {
                ReleaseAll();
                return;
            }

            _item.SetCarriedPhysics(HolderCount > 0);
        }


        /// <summary>Звільняє всі слоти і повідомляє носіїв. Тільки хост.</summary>
        public void ReleaseAll()
        {
            if (!Object.HasStateAuthority)
                return;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                NetworkId id = Holders[i];

                if (!id.IsValid)
                    continue;

                // спершу чистимо слот, щоб ForceRelease не викликав нас у відповідь
                Holders.Set(i, default);

                if (TryFindCarrier(id, out PlayerCarrier carrier))
                    carrier.ForceRelease();
            }

            SoloLift = false;
            _item.SetCarriedPhysics(false);
        }


        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority)
                return;

            // носій вийшов з гри разом із предметом у руках: інакше слот лишиться зайнятим назавжди
            bool changed = false;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                NetworkId id = Holders[i];

                if (!id.IsValid || Runner.TryFindObject(id, out _))
                    continue;

                Holders.Set(i, default);
                changed = true;
            }

            if (changed)
            {
                if (HolderCount > 0 && !IsLifted)
                    ReleaseAll();
                else
                    _item.SetCarriedPhysics(HolderCount > 0);
            }

            DragPin();
            SimulateCarriedPose();
            BreakIfStretched();
        }


        /// <summary>
        /// Волочіння: дальній кінець на землі їде за руками, як причіп.
        ///
        /// Предмет жорсткий, тож між pivot-ами двох слотів завжди та сама відстань L.
        /// Щотіку ставимо дальній кінець рівно на L від рук, по лінії, на якій він уже лежав.
        /// Поворот предмета з цього виходить сам: SolvePinned дивиться з кінця на руки,
        /// а кінець тягнеться лише туди, де руки ЗАРАЗ, тому на поворотах предмет
        /// повертає з запізненням і зрізає кут, а не крутиться разом із гравцем.
        ///
        /// Рахується тільки на хості, і хост не пересимульовує, тож анімована точка тримання
        /// тут безпечна. Клієнти отримують готову PinPosition через мережу.
        /// </summary>
        private void DragPin()
        {
            if (!_item.AllowDrag || !IsPartiallyLifted)
                return;

            int heldSlot = FirstOccupiedSlot();
            int freeSlot = FirstFreeSlot();

            if (heldSlot < 0 || freeSlot < 0 || !TryBuildAnchors(out _))
                return;

            float length = _item.GetSlotSpan(heldSlot, freeSlot);
            Vector3 hand = _anchors[0].HoldPosition;
            Vector3 pin = PinPosition;

            Vector3 flat = hand - pin;
            flat.y = 0f;
            float flatDistance = flat.magnitude;

            // рука точно над кінцем: напрямку немає, лишаємо як є
            if (flatDistance < 1e-4f)
                return;

            // скільки предмет займає по горизонталі, коли рука на висоті h над кінцем (Піфагор).
            // Рука вище за довжину предмета: кінці один над одним
            float height = hand.y - pin.y;
            float reach = Mathf.Sqrt(Mathf.Max(0f, length * length - height * height));

            // кінець завжди рівно на довжині від рук - і коли тягнуть, і коли штовхають.
            // Інакше при зближенні ближній кінець проскакував би повз руки
            Vector3 target = hand - flat / flatDistance * reach;

            // висота з моменту хвату: кінець ковзає підлогою, а не здіймається до рук
            target.y = pin.y;

            // обмеження швидкості згладжує момент хвату, коли кінцю треба доїхати на своє місце
            PinPosition = Vector3.MoveTowards(pin, target, _item.DragSlideSpeed * Runner.DeltaTime);
        }


        /// <summary>
        /// Поза піднятого предмета всередині симуляції. Це головне місце, а не LateUpdate:
        /// NetworkRigidbody знімає стан у AfterTick, тобто ще до LateUpdate, тож усе, що ми
        /// напишемо в трансформ пізніше, у знімок не потрапляє і на наступному BeforeAllTicks
        /// затирається старим мережевим станом. Саме через це відпущений предмет
        /// стрибав туди, де його підняли.
        /// </summary>
        private void SimulateCarriedPose()
        {
            if (!TrySolveCurrentPose(out Vector3 position, out Quaternion rotation))
                return;

            // Teleport ще й піднімає TeleportKey, тож Render не інтерполює крізь цю позу
            if (_networkRigidbody != null)
                _networkRigidbody.Teleport(position, rotation);
            else
                _item.SetBodyPose(position, rotation);
        }


        /// <summary>
        /// Предмет вирвало з рук: поштовх, падіння, різка корекція. Важкий предмет падає цілком.
        /// Під час часткового підйому не перевіряємо: носій і так прикутий на місці,
        /// а хват може фізично не дотягуватись до руки.
        /// </summary>
        private void BreakIfStretched()
        {
            // На спині перевіряти нічого: предмет жорстко сидить на точці кріплення,
            // а хват може бути за метр від неї, і великий предмет вилітав би з рук одразу.
            // Відпустити його можна лише свідомо
            if (!IsLifted || SoloLift)
                return;

            float breakSqrDistance = _item.BreakDistance * _item.BreakDistance;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                NetworkId id = Holders[i];

                if (!id.IsValid || !TryFindCarrier(id, out PlayerCarrier carrier))
                    continue;

                Transform carryPoint = carrier.GetCarryPoint(SoloLift);

                if (carryPoint == null)
                    continue;

                Vector3 offset = _item.GetGripCenter(i) - carryPoint.position;

                if (offset.sqrMagnitude <= breakSqrDistance)
                    continue;

                ReleaseAll();
                return;
            }
        }


        private bool TrySolveCurrentPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;

            if (HolderCount == 0 || !TryBuildAnchors(out int count))
                return false;

            var anchors = new System.ReadOnlySpan<CarryAnchor>(_anchors, 0, count);

            if (IsLifted)
                return _item.TrySolvePose(anchors, out position, out rotation);

            int freeSlot = FirstFreeSlot();

            if (freeSlot < 0)
                return _item.TrySolvePose(anchors, out position, out rotation);

            return CarryPoseSolver.SolvePinned(
                anchors[0],
                PinPosition,
                _item.GetPivotLocalPosition(freeSlot),
                _item.transform.rotation,
                out position,
                out rotation);
        }


        /// <summary>
        /// Чи піде цей предмет на спину одному носієві. Рішення приймається раз, у момент взяття:
        /// інакше воно змінювалось би на льоту, коли хтось підходить або відходить.
        /// </summary>
        private bool ResolveSoloLift(NetworkId holder)
        {
            // легкий предмет і так береться одним, окремий режим йому ні до чого
            if (!_item.AllowSoloHeavyCarry || _item.RequiredHolders <= 1)
                return false;

            return TryFindCarrier(holder, out PlayerCarrier carrier) && carrier.CanLiftHeavyItems;
        }


        private int FirstOccupiedSlot()
        {
            for (int i = 0; i < _item.SlotCount; i++)
                if (Holders[i].IsValid)
                    return i;

            return -1;
        }


        private int FirstFreeSlot()
        {
            for (int i = 0; i < _item.SlotCount; i++)
                if (!Holders[i].IsValid)
                    return i;

            return -1;
        }


        // ---------- Візуал (усі клієнти) ----------

        // Візуал на кадрі: точки тримання рухаються разом з анімацією, тож поза з симуляції
        // (раз на тік) виглядала б ривками. Мережевого стану тут не чіпаємо
        private void LateUpdate()
        {
            if (!IsStateReady)
                return;

            // Колайдери вимикаємо ЛИШЕ коли предмет повністю піднятий. Частково піднятий
            // мусить лишатися з колайдерами, інакше Physics.OverlapSphere у RadiusSearcher
            // його не бачить і другий гравець не може вчепитися за свій кінець
            _item.ApplyColliders(IsLifted);

            // після ApplyColliders: якщо колайдери щойно ввімкнулись, ігнор уже повернуто,
            // і тут лише прибираються ті, хто відпустив
            SyncIgnoredBodies();

            if (TrySolveCurrentPose(out Vector3 position, out Quaternion rotation))
                _item.ApplyPose(position, rotation);
        }


        /// <summary>
        /// Предмет не стикається з тілами власних носіїв. Виконується на всіх машинах:
        /// фізика в кожного своя, а носія штовхало б і в симуляції хоста, і в передбаченні клієнта.
        /// Дешево, бо перераховується лише коли змінився склад тримачів.
        /// </summary>
        private void SyncIgnoredBodies()
        {
            bool changed = false;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                if (_ignoredFor[i].Equals(Holders[i]))
                    continue;

                changed = true;
                break;
            }

            if (!changed)
                return;

            _bodyBuffer.Clear();

            for (int i = 0; i < _item.SlotCount; i++)
            {
                NetworkId id = Holders[i];

                if (!id.IsValid)
                    continue;

                // носій ще не з'явився на цьому клієнті: нічого не запам'ятовуємо, спробуємо наступного кадру
                if (!TryFindCarrier(id, out PlayerCarrier carrier))
                    return;

                _bodyBuffer.AddRange(carrier.BodyColliders);
            }

            for (int i = 0; i < _item.SlotCount; i++)
                _ignoredFor[i] = Holders[i];

            _item.SetIgnoredBodies(_bodyBuffer);
        }


        /// <summary>
        /// Збирає защіпки по зайнятих слотах. false, якщо хоч одного носія ще немає на цьому
        /// клієнті: позу рахуємо тільки коли на місці ВСІ тримачі, інакше предмет смикне в один кінець.
        /// </summary>
        private bool TryBuildAnchors(out int count)
        {
            count = 0;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                NetworkId id = Holders[i];

                if (!id.IsValid)
                    continue;

                // пізній клієнт: об'єкт носія може з'явитися на кілька кадрів пізніше за стан
                if (!TryFindCarrier(id, out PlayerCarrier carrier))
                    return false;

                // на спині предмет кріпиться до іншої точки персонажа; руки лишаються ті самі
                Transform holdPoint = carrier.GetCarryPoint(SoloLift);

                if (holdPoint == null)
                    return false;

                // на спині геометрія хвату береться з окремого слота, якщо він заданий
                int poseSlot = _item.GetPoseSlot(i, SoloLift);

                _anchors[count++] = new CarryAnchor(
                    holdPoint.position,
                    holdPoint.rotation,
                    _item.GetPivotLocalPosition(poseSlot),
                    _item.GetPivotLocalRotation(poseSlot));
            }

            return count > 0;
        }


        // ---------- Узгодження руху ----------

        /// <summary>
        /// Де лежить дальній кінець, поки предмет піднятий лише за один край.
        /// За ним тримач повертається обличчям до предмета.
        /// PinPosition мережева, тож читати її з передбачення руху на клієнті безпечно,
        /// на відміну від анімованих точок тримання.
        /// </summary>
        public bool TryGetPinPosition(out Vector3 pin)
        {
            pin = default;

            if (!IsPartiallyLifted)
                return false;

            pin = PinPosition;
            return true;
        }


        public int CollectHolderIntents(Vector2[] buffer, int excludeSlot)
        {
            if (!IsStateReady)
                return 0;

            int count = 0;

            for (int i = 0; i < _item.SlotCount && count < buffer.Length; i++)
            {
                if (i == excludeSlot)
                    continue;

                NetworkId id = Holders[i];

                if (!id.IsValid || !TryFindCarrier(id, out PlayerCarrier carrier))
                    continue;

                buffer[count++] = carrier.MoveIntent;
            }

            return count;
        }


        /// <summary>
        /// Правильна відстань між хватом цього слота і хватом напарника.
        /// Для предмета на два слоти це просто відстань між двома pivot-ами;
        /// якщо колись слотів стане більше, береться перший інший зайнятий.
        /// </summary>
        public bool TryGetRequiredSpan(int slot, out float span)
        {
            span = 0f;

            if (!IsStateReady || !_item.IsValidSlot(slot))
                return false;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                if (i == slot || !Holders[i].IsValid)
                    continue;

                span = _item.GetSlotSpan(slot, i);
                return true;
            }

            return false;
        }


        /// <summary>
        /// Середина позицій решти носіїв (крім excludeSlot). За нею носій повертається
        /// обличчям до напарника.
        ///
        /// Беремо корінь мережевого об'єкта носія, а не його точку тримання: та є дитиною
        /// моделі й рухається разом з анімацією, якої Fusion на пересимуляції не відкочує.
        /// Викликається із симуляції руху, тож джерело мусить бути мережевим.
        /// </summary>
        public bool TryGetOtherHoldersCenter(int excludeSlot, out Vector3 center)
        {
            center = default;

            if (!IsStateReady)
                return false;

            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                if (i == excludeSlot)
                    continue;

                NetworkId id = Holders[i];

                if (!id.IsValid || !TryFindCarrier(id, out PlayerCarrier carrier))
                    continue;

                sum += carrier.Object.transform.position;
                count++;
            }

            if (count == 0)
                return false;

            center = sum / count;
            return true;
        }


        /// <summary>
        /// Вісь перенесення у площині XZ: від хвату цього слота до хватів решти тримачів.
        /// Рух уздовж неї спільний, поперек - власний (див. CarryMotionResolver).
        /// </summary>
        public bool TryGetCarryAxis(int slot, out Vector2 axis)
        {
            axis = default;

            if (!IsStateReady || !_item.IsValidSlot(slot))
                return false;

            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int i = 0; i < _item.SlotCount; i++)
            {
                if (i == slot || !Holders[i].IsValid)
                    continue;

                sum += _item.GetGripCenter(i);
                count++;
            }

            if (count == 0)
                return false;

            Vector3 direction = sum / count - _item.GetGripCenter(slot);
            axis = new Vector2(direction.x, direction.z);

            if (axis.sqrMagnitude < 1e-6f)
                return false;

            axis.Normalize();
            return true;
        }


        private bool TryFindCarrier(NetworkId id, out PlayerCarrier carrier)
        {
            for (int i = 0; i < _cachedCarriers.Length; i++)
            {
                // знищений об'єкт Unity дорівнює null, тож застарілий запис сам стає промахом
                if (_cachedCarriers[i] == null || !_cachedHolderIds[i].Equals(id))
                    continue;

                carrier = _cachedCarriers[i];
                return true;
            }

            carrier = null;

            if (!Runner.TryFindObject(id, out NetworkObject holderObject))
                return false;

            // PlayerCarrier може висіти не на корені з NetworkObject, а на дочірньому об'єкті
            // (Fusion це дозволяє), тому TryGetComponent на корені його не бачить
            carrier = holderObject.GetComponentInChildren<PlayerCarrier>(true);

            if (carrier == null)
                return false;

            _cachedHolderIds[_cacheCursor] = id;
            _cachedCarriers[_cacheCursor] = carrier;
            _cacheCursor = (_cacheCursor + 1) % _cachedCarriers.Length;

            return true;
        }
    }
}
