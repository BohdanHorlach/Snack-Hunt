using UnityEngine;


namespace Assets.Scripts.Extraction
{
    /// <summary>
    /// Підйом предмета плитою вздовж паркана. Для тесту плита - звичайна плита: цей компонент
    /// висить на ній і рухає її між двома маркерами. Коли дійде до справжнього крана на joint-ах,
    /// міняється тільки нутрощі SetProgress, контракт лишається той самий.
    ///
    /// Предмет чіпляється одразу (AttachProgress = 0): плита вже стоїть унизу, гравець кидає
    /// здобич прямо на неї, і вона магнітиться до пивота.
    /// </summary>
    public class FenceLiftCarrier : MonoBehaviour, IExtractionCarrier
    {
        [Header("Path")]
        [Tooltip("Marker where the plate waits for an item (bottom).")]
        [SerializeField] private Transform _downPoint;

        [Tooltip("Marker above the fence where the plate ends up (top).")]
        [SerializeField] private Transform _upPoint;

        [Tooltip("Where the item sits on the plate. Usually an empty child of the plate.")]
        [SerializeField] private Transform _grabPivot;

        [Header("Timing")]
        [SerializeField, Min(0.1f)] private float _duration = 2.5f;

        [Tooltip("Vertical travel over normalized time. Flat start reads as the winch taking up slack.")]
        [SerializeField] private AnimationCurve _travel = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Return")]
        [Tooltip("Seconds the plate takes to come back down after the item is gone.")]
        [SerializeField, Min(0f)] private float _returnDuration = 1.5f;

        private float _returnTimer;
        private bool _busy;

        public float Duration => _duration;
        public float AttachProgress => 0f;
        public Transform GrabPivot => _grabPivot;
        public bool IsReady => !_busy && _returnTimer <= 0f;


        private void Reset()
        {
            _grabPivot = transform;
        }


        private void Awake()
        {
            SnapTo(0f);
        }


        public void Begin(Vector3 itemPosition, Quaternion itemRotation)
        {
            _busy = true;
            _returnTimer = 0f;
            SnapTo(0f);
        }


        public void SetProgress(float progress)
        {
            SnapTo(progress);
        }


        public void End()
        {
            _busy = false;
            _returnTimer = _returnDuration;
        }


        private void Update()
        {
            if (_busy || _returnTimer <= 0f)
                return;

            // плита повзе назад униз, щоб наступний предмет було куди класти
            _returnTimer -= Time.deltaTime;
            float t = _returnDuration > 0f ? Mathf.Clamp01(_returnTimer / _returnDuration) : 0f;
            SnapTo(t);
        }


        private void SnapTo(float progress)
        {
            if (_downPoint == null || _upPoint == null)
                return;

            float t = _travel.Evaluate(Mathf.Clamp01(progress));

            transform.SetPositionAndRotation(
                Vector3.LerpUnclamped(_downPoint.position, _upPoint.position, t),
                Quaternion.SlerpUnclamped(_downPoint.rotation, _upPoint.rotation, t));
        }


        private void OnDrawGizmosSelected()
        {
            if (_downPoint == null || _upPoint == null)
                return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(_downPoint.position, _upPoint.position);
            Gizmos.DrawWireSphere(_downPoint.position, 0.15f);
            Gizmos.DrawWireSphere(_upPoint.position, 0.15f);
        }
    }
}
