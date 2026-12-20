using UnityEngine;


namespace Assets.Scripts.Player.Animating
{
    /// <summary>
    /// Процедурний нахил корпусу: загальний кут розподіляється між кістками хребта,
    /// кожна отримує свою частку. Це не IK - цілі в просторі немає, є кутове зміщення
    /// пози, яке накладається поверх кліпу.
    ///
    /// Працює в тому ж конвеєрі, що й HandIK: якщо заданий SteppedAnimator, поза правиться
    /// лише на кроках анімації, тож нахил іде тими самими ривками, що й усе тіло.
    ///
    /// Порядок виконання 50 - раніше за HoldableItemSync (150) і HandIK (200).
    /// Точка тримання сидить на хребті, тож спершу має стати на місце корпус,
    /// і вже по ньому рахуються поза предмета й руки.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class SpineBend : MonoBehaviour
    {
        [Tooltip("Spine bones from bottom to top: Spine, Spine1, Spine2... Hips are left alone.")]
        [SerializeField] private Transform[] _bones;

        [Tooltip("Full bend angle at weight 1. A negative value bends backwards.")]
        [SerializeField, Range(-90f, 90f)] private float _maxAngle = 30f;

        [Tooltip("How the angle is spread along the chain: 0 = lower spine, 1 = upper. " +
                 "Weight at the bottom bends at the waist, an even weight arcs through the whole torso.")]
        [SerializeField] private AnimationCurve _distribution = AnimationCurve.Linear(0f, 1f, 1f, 1f);

        [Tooltip("Optional: the head to counter-rotate so it keeps looking forward.")]
        [SerializeField] private Transform _head;

        [SerializeField, Range(0f, 1f)] private float _headCompensation = 1f;

        [Tooltip("Without it the bend is updated every frame; with it, only on animation steps.")]
        [SerializeField] private SteppedAnimator _stepper;

        [Tooltip("Speed at which the bend rises and falls (units per second).")]
        [SerializeField, Min(0.1f)] private float _weightSpeed = 6f;

        private float _goalWeight;
        private float _weight;
        private bool _stepPending;
        private float _lastApplyTime;

        /// <summary>Чи нахил замовлений. Не те саме, що вже доїхав до повного кута.</summary>
        public bool IsBent => _goalWeight > 0f;

        /// <summary>Поточна глибина нахилу 0..1 з урахуванням плавності.</summary>
        public float Weight => _weight;


        /// <summary>Глибина нахилу 0..1. Проміжні значення - під важчі предмети.</summary>
        public void SetBend(float amount)
        {
            _goalWeight = Mathf.Clamp01(amount);
        }


        public void SetBend(bool bent)
        {
            SetBend(bent ? 1f : 0f);
        }


        private void Reset()
        {
            _stepper = GetComponentInParent<SteppedAnimator>();
        }


        private void OnEnable()
        {
            _lastApplyTime = Time.time;

            if (_stepper != null)
                _stepper.Stepped += OnStepped;
        }


        private void OnDisable()
        {
            if (_stepper != null)
                _stepper.Stepped -= OnStepped;
        }


        private void OnStepped()
        {
            _stepPending = true;
        }


        // LateUpdate: Animator на цьому кадрі вже відпрацював (SteppedAnimator робить це в Update)
        private void LateUpdate()
        {
            if (_bones == null || _bones.Length == 0)
                return;

            // Між кроками кістки лишаються в позі, яку ми вже поставили, і правити її вдруге не можна:
            // Animator перезаписує локальні повороти лише на кроці, тож інакше нахил
            // накопичувався б кадр за кадром і персонаж склався б навпіл
            if (_stepper != null && !_stepPending)
                return;

            _stepPending = false;

            // час між застосуваннями: пауза в кілька секунд не повинна одразу дати повний нахил
            float deltaTime = Mathf.Min(Time.time - _lastApplyTime, 0.25f);
            _lastApplyTime = Time.time;

            _weight = Mathf.MoveTowards(_weight, _goalWeight, _weightSpeed * deltaTime);

            // вага дійшла до нуля: далі кліп сам керує хребтом
            if (_weight <= 0f)
                return;

            Apply(_weight);
        }


        private void Apply(float weight)
        {
            float total = _maxAngle * weight;
            float sum = 0f;

            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i] != null)
                    sum += Mathf.Max(DistributionAt(i), 0f);

            if (sum <= 1e-4f)
                return;

            for (int i = 0; i < _bones.Length; i++)
            {
                Transform bone = _bones[i];

                if (bone == null)
                    continue;

                float share = Mathf.Max(DistributionAt(i), 0f) / sum;

                // Вісь нахилу - "вправо" кореня моделі, тобто цього об'єкта: він повертається
                // разом з персонажем і сам у ланцюжок не входить, тож при згинанні не їде.
                // Переводимо її в локальні координати кістки, бо осі рига зі світом не вирівняні
                // і поворот навколо власної осі кістки повів би нахил убік.
                // Кістка читається після того, як повернулись її батьки в ланцюжку,
                // тож їхній внесок тут уже врахований
                Vector3 axis = bone.InverseTransformDirection(transform.right);
                bone.localRotation *= Quaternion.AngleAxis(total * share, axis);
            }

            // голова лишається дивитись уперед, інакше персонаж втикається носом у підлогу
            if (_head != null && _headCompensation > 0f)
                _head.rotation = Quaternion.AngleAxis(-total * _headCompensation, transform.right) * _head.rotation;
        }


        private float DistributionAt(int index)
        {
            if (_bones.Length <= 1)
                return 1f;

            return _distribution.Evaluate(index / (float)(_bones.Length - 1));
        }
    }
}
