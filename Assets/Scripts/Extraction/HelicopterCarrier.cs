using UnityEngine;


namespace Assets.Scripts.Extraction
{
    /// <summary>
    /// Іграшковий гелікоптер: прилітає до впущеного предмета, чіпляє його клешнею і забирає вгору.
    /// Для тесту це куб із порожнім дочірнім об'єктом на кінці клешні - саме його поклади в _grabPivot.
    ///
    /// Цикл ділиться на дві фази по AttachProgress:
    ///   0 .. attach  - підліт від точки спокою до предмета, предмет лежить на землі;
    ///   attach .. 1  - підйом і відліт, предмет уже висить на пивоті.
    ///
    /// Позиція підльоту рахується так, щоб із предметом збігся саме пивот, а не центр корпусу,
    /// інакше клешня зависне поруч із їжею.
    /// </summary>
    public class HelicopterCarrier : MonoBehaviour, IExtractionCarrier
    {
        [Header("Path")]
        [Tooltip("Where the helicopter waits between runs (off to the side or above the level).")]
        [SerializeField] private Transform _idlePoint;

        [Tooltip("Where it flies off to with the loot. Can be the same as idle.")]
        [SerializeField] private Transform _exitPoint;

        [Tooltip("Claw tip. Must be a child of this object.")]
        [SerializeField] private Transform _grabPivot;

        [Header("Timing")]
        [SerializeField, Min(0.1f)] private float _duration = 4f;

        [Tooltip("Normalized time at which the claw closes on the item.")]
        [SerializeField, Range(0.05f, 0.95f)] private float _attachProgress = 0.4f;

        [SerializeField] private AnimationCurve _approach = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve _departure = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Flavor")]
        [Tooltip("Hover wobble amplitude in meters. Zero to disable.")]
        [SerializeField, Min(0f)] private float _bobAmplitude = 0.08f;

        [SerializeField, Min(0f)] private float _bobFrequency = 3f;

        [Tooltip("Optional rotor to spin while flying.")]
        [SerializeField] private Transform _rotor;

        [SerializeField] private float _rotorSpeed = 1440f;

        private Vector3 _pivotOffset;
        private Vector3 _grabPosition;
        private bool _busy;

        public float Duration => _duration;
        public float AttachProgress => _attachProgress;
        public Transform GrabPivot => _grabPivot;
        public bool IsReady => !_busy;


        private void Reset()
        {
            _grabPivot = transform;
        }


        private void Awake()
        {
            // зміщення клешні від центру корпусу у власних координатах: лишається сталим,
            // поки корпус не крутиться, тож рахуємо раз
            _pivotOffset = _grabPivot != null
                ? transform.InverseTransformPoint(_grabPivot.position)
                : Vector3.zero;

            ReturnToIdle();
        }


        public void Begin(Vector3 itemPosition, Quaternion itemRotation)
        {
            _busy = true;

            // ставимо корпус так, щоб пивот опинився рівно на предметі
            _grabPosition = itemPosition - transform.rotation * _pivotOffset;

            SetProgress(0f);
        }


        public void SetProgress(float progress)
        {
            float t = Mathf.Clamp01(progress);
            Vector3 position;

            if (t <= _attachProgress)
            {
                float phase = _attachProgress > 0f ? t / _attachProgress : 1f;
                position = Vector3.LerpUnclamped(
                    IdlePosition, _grabPosition, _approach.Evaluate(phase));
            }
            else
            {
                float phase = (t - _attachProgress) / (1f - _attachProgress);
                position = Vector3.LerpUnclamped(
                    _grabPosition, ExitPosition, _departure.Evaluate(phase));
            }

            // похитування: суто візуальне, але воно й на землі, і в польоті читається як "він летить",
            // а не "кубик їде по рейці". Час беремо мережевий через прогрес, щоб не розходилось
            if (_bobAmplitude > 0f)
                position.y += Mathf.Sin(t * _duration * _bobFrequency * Mathf.PI * 2f) * _bobAmplitude;

            transform.position = position;
        }


        public void End()
        {
            _busy = false;
            ReturnToIdle();
        }


        private void Update()
        {
            if (_rotor != null)
                _rotor.Rotate(Vector3.up, _rotorSpeed * Time.deltaTime, Space.Self);
        }


        private void ReturnToIdle()
        {
            transform.position = IdlePosition;
        }


        private Vector3 IdlePosition => _idlePoint != null ? _idlePoint.position : transform.position;
        private Vector3 ExitPosition => _exitPoint != null ? _exitPoint.position : IdlePosition;


        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;

            if (_idlePoint != null)
                Gizmos.DrawWireSphere(_idlePoint.position, 0.2f);

            if (_exitPoint != null)
                Gizmos.DrawWireSphere(_exitPoint.position, 0.2f);

            if (_grabPivot != null)
                Gizmos.DrawWireCube(_grabPivot.position, Vector3.one * 0.1f);
        }
    }
}
