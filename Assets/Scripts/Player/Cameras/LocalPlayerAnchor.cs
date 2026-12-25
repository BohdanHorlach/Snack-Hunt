using Fusion;
using System;
using UnityEngine;


namespace Assets.Scripts.Player.Cameras
{
    /// <summary>
    /// Додає точку (ціль камери) в ієрархію локального гравця. Прив'язка суто локальна,
    /// нічого не синхронізується: у кожного клієнта своя точка і свій гравець.
    ///
    /// Зміщення точки відносно гравця — це її власна локальна позиція: при перепарентингу
    /// локальні значення зберігаються, тож висоту задаєш просто трансформом точки.
    ///
    /// Переприв'язується сама: після респавна, реконекту чи зміни InputAuthority об'єкт гравця
    /// інший, і точка переїжджає до нього. Поки гравця немає — повертається на своє початкове місце.
    /// </summary>
    public class LocalPlayerAnchor : MonoBehaviour
    {
        [SerializeField] private Transform _point;

        [Header("Rebind")]
        [SerializeField, Min(0f)] private float _rebindInterval = 0.25f;

        private NetworkRunner _runner;
        private Transform _homeParent;
        private Transform _target;
        private float _nextRebindCheck;

        /// <summary>Корінь локального гравця, або null, поки прив'язки немає.</summary>
        public Transform Target => _target;
        public bool IsBound => _target != null;

        /// <summary>Прилітає при кожній зміні цілі (у т.ч. null при втраті). Для камери, HUD тощо.</summary>
        public event Action<Transform> TargetChanged;


        private void Awake()
        {
            if (_point == null)
            {
                enabled = false;
                return;
            }

            _homeParent = _point.parent;
        }


        private void OnDisable()
        {
            SetTarget(null);
            _nextRebindCheck = 0f;
        }


        private void Update()
        {
            if (Time.unscaledTime < _nextRebindCheck)
                return;

            _nextRebindCheck = Time.unscaledTime + _rebindInterval;
            EnsureBound();
        }


        /// <summary>Прив'язати вручну, не чекаючи опитування (напр. одразу після спавна).</summary>
        public void Bind(Transform target)
        {
            SetTarget(target);
        }


        public void Unbind()
        {
            SetTarget(null);
        }


        private void EnsureBound()
        {
            NetworkRunner runner = ResolveRunner();

            if (runner == null || !runner.IsRunning)
            {
                SetTarget(null);
                return;
            }

            // TryGetPlayerObject працює лише доти, доки хост тримає SetPlayerObject актуальним
            if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject playerObject) || playerObject == null)
            {
                SetTarget(null);
                return;
            }

            SetTarget(playerObject.transform);
        }


        private NetworkRunner ResolveRunner()
        {
            if (_runner != null && _runner.IsRunning)
                return _runner;

            _runner = null;

            for (int i = 0; i < NetworkRunner.Instances.Count; i++)
            {
                NetworkRunner candidate = NetworkRunner.Instances[i];

                if (candidate != null && candidate.IsRunning)
                {
                    _runner = candidate;
                    break;
                }
            }

            return _runner;
        }


        private void SetTarget(Transform target)
        {
            if (_point == null)
                return;

            // Перевіряємо і батька: якщо точку хтось перечепив, наступна перевірка поверне її на місце
            Transform desiredParent = target != null ? target : _homeParent;

            if (_target == target && _point.parent == desiredParent)
                return;

            // worldPositionStays = false: локальна позиція точки і є її зміщенням від батька
            _point.SetParent(desiredParent, worldPositionStays: false);

            if (_target == target)
                return;

            _target = target;
            TargetChanged?.Invoke(target);
        }
    }
}
