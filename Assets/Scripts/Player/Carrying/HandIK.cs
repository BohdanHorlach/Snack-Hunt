using Assets.Scripts.Player.Animating;
using UnityEngine;
using UnityEngine.Animations.Rigging;


namespace Assets.Scripts.Player.Carrying
{
    /// <summary>
    /// IK однієї руки: власний двокістковий солвер (плече - лікоть - кисть), без Animation Rigging.
    /// Працює і з вимкненим Animator, який оновлюється вручну (SteppedAnimator): розв'язок рахується
    /// одразу після кроку анімації, а між кроками кістки лишаються в тій самій позі,
    /// тож руки рухаються кроками, як і решта тіла.
    ///
    /// TwoBoneIKConstraint тут лише джерело кісток (Root/Mid/Tip/Hint). Його вага завжди 0,
    /// тож Rig його не застосовує і з солвером не конфліктує.
    ///
    /// Локальний, без мережі: точки хвату однакові у всіх клієнтів.
    /// </summary>
    [DefaultExecutionOrder(200)] // після PlayerCarrier (100), який ставить предмет у руки
    public class HandIK : MonoBehaviour
    {
        [Tooltip("Only used to read its Root, Mid, Tip and Hint bones. The constraint weight is not changed.")]
        [SerializeField] private TwoBoneIKConstraint _constraint;

        [Tooltip("Optional: the grip pose is placed here so it is visible in the scene.")]
        [SerializeField] private Transform _target;

        [Tooltip("Without it the IK is solved every frame; with it, only on animation steps (stop-motion).")]
        [SerializeField] private SteppedAnimator _stepper;

        [Tooltip("Speed at which the IK weight rises and falls (units per second).")]
        [SerializeField, Min(0.1f)] private float _weightSpeed = 6f;

        [Tooltip("How closely the hand copies the rotation of the item's grip (0 = keep the rotation from the animation).")]
        [SerializeField, Range(0f, 1f)] private float _rotationWeight = 1f;

        private Transform _root;
        private Transform _mid;
        private Transform _tip;
        private Transform _hint;

        private Transform _grip;
        private float _goalWeight;
        private float _weight;
        private bool _stepPending;
        private float _lastSolveTime;


        private void Awake()
        {
            // constraint лишається в rig лише як "паспорт" кісток; сам нічого не рухає
            _constraint.weight = 0f;

            var data = _constraint.data;
            _root = data.root;
            _mid = data.mid;
            _tip = data.tip;
            _hint = data.hint;

            if (_root == null || _mid == null || _tip == null)
            {
                Debug.LogError("[HandIK] Root, Mid or Tip is not assigned on the constraint", this);
                enabled = false;
            }
        }


        private void OnEnable()
        {
            _lastSolveTime = Time.time;

            if (_stepper != null)
                _stepper.Stepped += OnStepped;
        }


        private void OnDisable()
        {
            if (_stepper != null)
                _stepper.Stepped -= OnStepped;
        }


        public void Grab(Transform grip)
        {
            _grip = grip;
            _goalWeight = grip != null ? 1f : 0f;
        }


        public void Release()
        {
            _goalWeight = 0f;
        }


        private void OnStepped()
        {
            _stepPending = true;
        }


        // LateUpdate: Animator уже оновився (SteppedAnimator робить це в Update),
        // а PlayerCarrier уже поставив предмет у руки, тож грип на актуальному місці
        private void LateUpdate()
        {
            if (_stepper != null && !_stepPending)
                return;

            _stepPending = false;

            // час між розв'язками: пауза в кілька секунд не повинна одразу дати повну вагу
            float deltaTime = Mathf.Min(Time.time - _lastSolveTime, 0.25f);
            _lastSolveTime = Time.time;

            _weight = Mathf.MoveTowards(_weight, _goalWeight, _weightSpeed * deltaTime);

            if (_weight <= 0f)
            {
                // предмет відпущений, вага дійшла до нуля: далі кліп сам керує рукою
                if (_goalWeight <= 0f)
                    _grip = null;

                return;
            }

            if (_grip == null)
                return;

            if (_target != null)
                _target.SetPositionAndRotation(_grip.position, _grip.rotation);

            Solve(_grip.position, _grip.rotation, _weight);
        }


        private void Solve(Vector3 targetPosition, Quaternion targetRotation, float weight)
        {
            // поза з анімації: до неї повертаємось при вазі < 1
            ArmRotations animated = CaptureRotations();

            Vector3 shoulder = _root.position;
            Vector3 elbowNow = _mid.position;
            Vector3 handNow = _tip.position;

            float upperLength = (elbowNow - shoulder).magnitude;
            float lowerLength = (handNow - elbowNow).magnitude;
            Vector3 toTarget = targetPosition - shoulder;
            float distance = toTarget.magnitude;

            if (upperLength < 1e-4f || lowerLength < 1e-4f || distance < 1e-4f)
                return;

            Vector3 direction = toTarget / distance;
            float reach = ClampReach(distance, upperLength, lowerLength);
            Vector3 reachPoint = shoulder + direction * reach;

            Vector3 elbowSide = ResolveElbowSide(shoulder, elbowNow, direction);
            Vector3 elbow = ComputeElbowPosition(
                shoulder, direction, elbowSide, upperLength, lowerLength, reach);

            AimBones(shoulder, elbowNow, elbow, reachPoint);
            ApplyTipRotation(targetRotation);
            BlendWithAnimation(animated, weight);
        }


        private ArmRotations CaptureRotations()
        {
            return new ArmRotations(_root.localRotation, _mid.localRotation, _tip.localRotation);
        }


        // Рука не може дотягнутись далі за суму кісток і ближче за їх різницю
        private static float ClampReach(float distance, float upperLength, float lowerLength)
        {
            float minReach = Mathf.Abs(upperLength - lowerLength) + 1e-3f;
            float maxReach = upperLength + lowerLength - 1e-3f;

            return Mathf.Clamp(distance, minReach, maxReach);
        }


        // На яку сторону вигинається лікоть: до Hint, а без нього лишаємо вигин з анімації.
        // Повертає одиничний вектор, перпендикулярний до напрямку плече -> ціль
        private Vector3 ResolveElbowSide(Vector3 shoulder, Vector3 elbowNow, Vector3 direction)
        {
            Vector3 pole = _hint != null ? _hint.position - shoulder : elbowNow - shoulder;
            Vector3 side = Vector3.ProjectOnPlane(pole, direction);

            if (side.sqrMagnitude < 1e-6f)
                side = Vector3.ProjectOnPlane(elbowNow - shoulder, direction);

            if (side.sqrMagnitude < 1e-6f)
                side = Vector3.ProjectOnPlane(Vector3.up, direction);

            return side.normalized;
        }


        // Трикутник плече-лікоть-кисть за теоремою косинусів: де лежить лікоть
        private static Vector3 ComputeElbowPosition(
            Vector3 shoulder, Vector3 direction, Vector3 side,
            float upperLength, float lowerLength, float reach)
        {
            float along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
            float height = Mathf.Sqrt(Mathf.Max(upperLength * upperLength - along * along, 0f));

            return shoulder + direction * along + side * height;
        }


        // Плече дивиться на лікоть, передпліччя на кисть
        private void AimBones(Vector3 shoulder, Vector3 elbowNow, Vector3 elbow, Vector3 reachPoint)
        {
            _root.rotation = Quaternion.FromToRotation(elbowNow - shoulder, elbow - shoulder) * _root.rotation;

            // після повороту плеча лікоть і кисть змінили положення: беремо їх заново
            Vector3 elbowAfter = _mid.position;
            Vector3 handAfter = _tip.position;

            _mid.rotation = Quaternion.FromToRotation(handAfter - elbowAfter, reachPoint - elbowAfter) * _mid.rotation;
        }


        private void ApplyTipRotation(Quaternion targetRotation)
        {
            if (_rotationWeight > 0f)
                _tip.rotation = Quaternion.Slerp(_tip.rotation, targetRotation, _rotationWeight);
        }


        // Перехід кліп -> IK: плавно (кроками, бо розв'язок теж іде кроками)
        private void BlendWithAnimation(ArmRotations animated, float weight)
        {
            if (weight >= 1f)
                return;

            _root.localRotation = Quaternion.Slerp(animated.Root, _root.localRotation, weight);
            _mid.localRotation = Quaternion.Slerp(animated.Mid, _mid.localRotation, weight);
            _tip.localRotation = Quaternion.Slerp(animated.Tip, _tip.localRotation, weight);
        }


        // Локальні повороти трьох кісток руки, зняті до розв'язку
        private readonly struct ArmRotations
        {
            public readonly Quaternion Root;
            public readonly Quaternion Mid;
            public readonly Quaternion Tip;

            public ArmRotations(Quaternion root, Quaternion mid, Quaternion tip)
            {
                Root = root;
                Mid = mid;
                Tip = tip;
            }
        }
    }
}
