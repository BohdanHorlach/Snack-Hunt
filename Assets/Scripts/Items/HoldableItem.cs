using Assets.Scripts.General.Attributes;
using System;
using System.Collections.Generic;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Предмет, який можна підняти. Звичайний MonoBehaviour: ніякої мережі, лише дані хвату,
    /// поза в руках і фізичний стан. Мережевий стан (хто тримає який слот) веде HoldableItemSync,
    /// він же щокадру віддає сюди точки тримання.
    ///
    /// Легкий предмет - один слот і RequiredHolders = 1.
    /// Важкий - два слоти і RequiredHolders = 2: перший гравець лише зачіпляється
    /// (предмет лишається лежати, руки вже на грипах), підйом стається, коли прийде другий.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class HoldableItem : MonoBehaviour
    {
        public const int MAX_SLOTS = 2;

        // Слот для перенесення на спині лежить поруч зі звичайними, за ними.
        // Індекс сталий і не залежить від того, скільки слотів заповнено:
        // так поза і руки адресуються тим самим int, що й у звичайному режимі
        public const int SOLO_SLOT = MAX_SLOTS;

        [SerializeField] private Rigidbody _rigidbody;

        [Tooltip("Grip slots. One element - a light item, two - an item for two players.")]
        [SerializeField] private CarrySlot[] _slots = new CarrySlot[1];

        [Tooltip("How many slots must be filled for the item to be lifted. More than 1 = heavy item.")]
        [SerializeField, Min(1)] private int _requiredHolders = 1;

        [Tooltip("Speed multiplier for the carriers while the item is lifted.")]
        [SerializeField, Range(0f, 1f)] private float _carriedSpeedMultiplier = 1f;

        [Tooltip("Speed multiplier while the item is only latched (fewer holders than required). " +
                 "0 = the player is pinned in place until a partner arrives.")]
        [SerializeField, Range(0f, 1f)] private float _latchedSpeedMultiplier = 0f;

        [Header("Dragging (one end on the ground)")]
        [Tooltip("Whether a single holder may drag this heavy item by one end while the other end " +
                 "slides along the ground. Off = the holder stays pinned in place (Latched Speed Multiplier).")]
        [SerializeField] private bool _allowDrag = true;

        [Tooltip("Speed multiplier while dragging.")]
        [SerializeField, Range(0f, 1f), ShowIf(nameof(_allowDrag))]
        private float _dragSpeedMultiplier = 0.35f;

        [Tooltip("How fast the end on the ground may slide, m/s. Smooths the moment of grabbing; " +
                 "keep it above the dragging speed, otherwise the item lags behind the hands.")]
        [SerializeField, Min(0.1f), ShowIf(nameof(_allowDrag))]
        private float _dragSlideSpeed = 6f;

        [SerializeField] private bool _allowJumpWhileCarried = true;

        [Header("Back carry (solo)")]
        [Tooltip("Whether this heavy item may be carried solo by a character able to do so. " +
                 "Turn off for something no single animal can lift under any circumstances.")]
        [SerializeField] private bool _allowSoloHeavyCarry = true;

        [Tooltip("A separate grip slot for the back: its own Pivot and its own hand points. " +
                 "While the Pivot is unset, back carry uses the slot that was grabbed.")]
        [SerializeField, ShowIf(nameof(_allowSoloHeavyCarry))] private CarrySlot _soloSlot;

        [Tooltip("Speed multiplier when a heavy item is carried solo, on the back.")]
        [SerializeField, Range(0f, 1f), ShowIf(nameof(_allowSoloHeavyCarry))]
        private float _soloCarriedSpeedMultiplier = 0.5f;

        [Tooltip("Depth of the torso bend under this item on the back. 1 = the full angle set in SpineBend.")]
        [SerializeField, Range(0f, 1f), ShowIf(nameof(_allowSoloHeavyCarry))]
        private float _backCarryBend = 1f;

        [Header("Tether")]
        [Tooltip("The distance between the carrier's hand and its grip at which movement away " +
                 "from the item starts being damped.")]
        [SerializeField, Min(0.05f)] private float _tetherDistance = 0.8f;

        [Tooltip("The distance at which the item is torn out of the hands (a push, a fall, lag). " +
                 "Only checked while the item is fully lifted.")]
        [SerializeField, Min(0.1f)] private float _breakDistance = 2f;

        [Header("Distance between carriers (heavy item)")]
        [Tooltip("How far the distance between carriers may deviate from the correct one " +
                 "before they start being pulled together. Below this value movement is left untouched.")]
        [SerializeField, Min(0.01f)] private float _spanTolerance = 0.15f;

        [Tooltip("Strength of the pull towards the correct distance. 0 = no pulling, " +
                 "1 = at double the tolerance movement is fully given over to the correction.")]
        [SerializeField, Range(0f, 1f)] private float _spanCorrection = 1f;


        private Collider[] _colliders;
        private Vector3[] _pivotLocalPositions;
        private Quaternion[] _pivotLocalRotations;
        private bool _collidersHeld;
        private bool _collidersApplied;

        // Колайдери тіл, з якими предмет зараз не стикається: його ж носії.
        // Тримаємо список, бо Unity скидає IgnoreCollision, коли колайдер вимикають і вмикають знову
        private readonly List<Collider> _ignoredBodies = new List<Collider>();

        public IHoldState HoldState { get; private set; }

        public int SlotCount => _slots.Length;
        public int RequiredHolders => Mathf.Clamp(_requiredHolders, 1, _slots.Length);
        public bool AllowJumpWhileCarried => _allowJumpWhileCarried;
        public bool AllowDrag => _allowDrag;
        public float DragSlideSpeed => _dragSlideSpeed;
        public float TetherDistance => _tetherDistance;
        public float BreakDistance => _breakDistance;
        public float SpanTolerance => _spanTolerance;
        public float SpanCorrection => _spanCorrection;
        public bool AllowSoloHeavyCarry => _allowSoloHeavyCarry;

        /// <summary>Чи заданий окремий слот під спину. Без нього сольне перенесення бере звичайний слот.</summary>
        public bool HasSoloSlot => _allowSoloHeavyCarry && _soloSlot.Pivot != null;
        public float BackCarryBend => _backCarryBend;
        public bool HasFreeSlot => HoldState != null && HoldState.HasFreeSlot;

        /// <summary>
        /// Множник швидкості для носія. Три випадки: зачеплений (ще не піднятий),
        /// піднятий як належить і піднятий самотужки на спині.
        /// </summary>
        public float SpeedMultiplier
        {
            get
            {
                if (HoldState == null)
                    return _latchedSpeedMultiplier;

                // піднятий лише за один край: або тягнемо, або стоїмо прикуті
                if (!HoldState.IsLifted)
                    return _allowDrag ? _dragSpeedMultiplier : _latchedSpeedMultiplier;

                return HoldState.IsSoloLift ? _soloCarriedSpeedMultiplier : _carriedSpeedMultiplier;
            }
        }


        public void BindHoldState(IHoldState state)
        {
            HoldState = state;
        }


        private void Reset()
        {
            _rigidbody = GetComponent<Rigidbody>();
        }


        private void OnValidate()
        {
            if (_slots == null || _slots.Length == 0)
                _slots = new CarrySlot[1];
            else if (_slots.Length > MAX_SLOTS)
                Array.Resize(ref _slots, MAX_SLOTS);

            _requiredHolders = Mathf.Clamp(_requiredHolders, 1, _slots.Length);
            _breakDistance = Mathf.Max(_breakDistance, _tetherDistance + 0.1f);
        }



        private void Awake()
        {
            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            // колайдери, які треба вимикати в руках (тригери не чіпаємо)
            _colliders = Array.FindAll(GetComponentsInChildren<Collider>(true), c => !c.isTrigger);

            CachePivots();
        }


        // Пози pivot-ів у локальних координатах кореня: рахуємо один раз, масштаб у рантаймі не міняється
        private void CachePivots()
        {
            Vector3 scale = transform.lossyScale;
            _pivotLocalPositions = new Vector3[SOLO_SLOT + 1];
            _pivotLocalRotations = new Quaternion[SOLO_SLOT + 1];

            for (int i = 0; i < _slots.Length; i++)
                CachePivot(i, _slots[i].Pivot, scale);

            CachePivot(SOLO_SLOT, _soloSlot.Pivot, scale);
        }


        private void CachePivot(int index, Transform pivot, Vector3 scale)
        {
            if (pivot == null)
            {
                _pivotLocalPositions[index] = Vector3.zero;
                _pivotLocalRotations[index] = Quaternion.identity;
                return;
            }

            _pivotLocalPositions[index] = Vector3.Scale(transform.InverseTransformPoint(pivot.position), scale);
            _pivotLocalRotations[index] = Quaternion.Inverse(transform.rotation) * pivot.rotation;
        }


        /// <summary>Справжній слот, який можна зайняти. Слот спини сюди не входить: за нього не хапаються.</summary>
        public bool IsValidSlot(int slot) => slot >= 0 && slot < _slots.Length;

        /// <summary>Слот, з якого можна взяти позу й руки: справжній або слот спини.</summary>
        public bool IsPoseSlot(int slot) => slot == SOLO_SLOT || IsValidSlot(slot);


        /// <summary>
        /// Який слот брати для пози і рук. Зайнятість і відпускання й далі адресуються
        /// справжнім слотом, а звідси береться лише геометрія хвату.
        /// </summary>
        public int GetPoseSlot(int slot, bool solo) => solo && HasSoloSlot ? SOLO_SLOT : slot;


        public Transform GetLeftGrip(int slot) => TryGetSlot(slot, out CarrySlot data) ? data.LeftGrip : null;

        public Transform GetRightGrip(int slot) => TryGetSlot(slot, out CarrySlot data) ? data.RightGrip : null;

        public Vector3 GetPivotLocalPosition(int slot) => IsPoseSlot(slot) ? _pivotLocalPositions[slot] : Vector3.zero;

        public Quaternion GetPivotLocalRotation(int slot) => IsPoseSlot(slot) ? _pivotLocalRotations[slot] : Quaternion.identity;


        private bool TryGetSlot(int slot, out CarrySlot data)
        {
            if (slot == SOLO_SLOT)
            {
                data = _soloSlot;
                return true;
            }

            if (IsValidSlot(slot))
            {
                data = _slots[slot];
                return true;
            }

            data = default;
            return false;
        }


        /// <summary>
        /// Відстань між pivot-ами двох слотів. Саме на такій відстані мають стояти носії,
        /// щоб предмет лежав у руках, а не висів між ними. Величина стала (масштаб уже врахований),
        /// тож її можна рахувати в симуляції без ризику недетермінізму.
        /// </summary>
        public float GetSlotSpan(int a, int b)
        {
            if (_pivotLocalPositions == null || !IsValidSlot(a) || !IsValidSlot(b))
                return 0f;

            return Vector3.Distance(_pivotLocalPositions[a], _pivotLocalPositions[b]);
        }


        public Vector3 GetPivotWorldPosition(int slot)
        {
            Transform pivot = TryGetSlot(slot, out CarrySlot data) ? data.Pivot : null;
            return pivot != null ? pivot.position : transform.position;
        }


        /// <summary>Середина між грипами слота: за нею міряємо поводок.</summary>
        public Vector3 GetGripCenter(int slot)
        {
            Transform left = GetLeftGrip(slot);
            Transform right = GetRightGrip(slot);

            if (left != null && right != null)
                return (left.position + right.position) * 0.5f;

            if (left != null)
                return left.position;

            if (right != null)
                return right.position;

            return GetPivotWorldPosition(slot);
        }


        /// <summary>
        /// Найближчий до рук вільний слот, або -1. Беремо саме слот, а не предмет:
        /// до дивана двоє підходять з різних кінців, і кожен має вчепитися за свій.
        /// </summary>
        public int FindClosestFreeSlot(Vector3 worldPosition)
        {
            int best = -1;
            float bestSqrDistance = float.MaxValue;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (HoldState != null && !HoldState.IsSlotFree(i))
                    continue;

                Transform pivot = _slots[i].Pivot;
                Vector3 point = pivot != null ? pivot.position : transform.position;
                float sqrDistance = (point - worldPosition).sqrMagnitude;

                if (sqrDistance >= bestSqrDistance)
                    continue;

                bestSqrDistance = sqrDistance;
                best = i;
            }

            return best;
        }


        /// <summary>Поза предмета за точками тримання. Нічого не змінює, лише рахує.</summary>
        public bool TrySolvePose(ReadOnlySpan<CarryAnchor> anchors, out Vector3 position, out Quaternion rotation)
        {
            return CarryPoseSolver.Solve(anchors, out position, out rotation);
        }


        /// <summary>Візуальна поза на кадрі (render). Мережевого стану не чіпає.</summary>
        public void ApplyPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }


        /// <summary>
        /// Запасний шлях для предметів без NetworkRigidbody: ставимо позу прямо в тіло.
        /// Викликати лише всередині симуляції, інакше знімок її не захопить.
        /// </summary>
        public void SetBodyPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            _rigidbody.position = position;
            _rigidbody.rotation = rotation;
        }


        /// <summary>Тільки хост: піднятий предмет не має власної фізики.</summary>
        public void SetCarriedPhysics(bool lifted)
        {
            if (lifted)
            {
                // швидкості обнуляємо до переходу в kinematic, інакше Unity лається
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }

            _rigidbody.isKinematic = lifted;
        }


        /// <summary>Усі клієнти: візуальний бік стану, виводиться з мережевого значення.</summary>
        public void ApplyColliders(bool lifted)
        {
            if (_collidersApplied && _collidersHeld == lifted)
                return;

            _collidersHeld = lifted;
            _collidersApplied = true;

            foreach (Collider col in _colliders)
                col.enabled = !lifted;

            // увімкнення колайдера скидає IgnoreCollision: повертаємо ігнор тим, хто ще тримає
            if (!lifted)
                foreach (Collider body in _ignoredBodies)
                    SetIgnored(body, true);
        }


        /// <summary>
        /// З ким предмет не має стикатися: колайдери тіл його носіїв. Замінює весь набір:
        /// тим, кого в ньому більше немає, зіткнення повертаються.
        ///
        /// Інакше частково піднятий предмет, кінематичний і з увімкненими колайдерами,
        /// заходить у капсулу того, хто його тримає, і безкінечно його виштовхує:
        /// гравець відсувається, рука теж, предмет іде слідом і знову в капсулі.
        /// </summary>
        public void SetIgnoredBodies(List<Collider> bodies)
        {
            foreach (Collider old in _ignoredBodies)
                if (!bodies.Contains(old))
                    SetIgnored(old, false);

            foreach (Collider body in bodies)
                if (!_ignoredBodies.Contains(body))
                    SetIgnored(body, true);

            _ignoredBodies.Clear();
            _ignoredBodies.AddRange(bodies);
        }


        private void SetIgnored(Collider body, bool ignore)
        {
            // IgnoreCollision вимагає, щоб обидва колайдери були активні, інакше сиплеться помилками.
            // Вимкнений колайдер ні з чим і так не стикається, а при увімкненні ApplyColliders повторить
            if (body == null || !body.enabled || !body.gameObject.activeInHierarchy)
                return;

            foreach (Collider own in _colliders)
                if (own.enabled && own.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(own, body, ignore);
        }
    }
}
