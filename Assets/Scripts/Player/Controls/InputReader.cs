using UnityEngine;
using UnityEngine.InputSystem;


namespace Assets.Scripts.Player.Controls
{
    /// <summary>
    /// Читає мапу "Player" з InputSystem_Actions через компонент PlayerInput.
    /// Статичний доступ у стилі Bullet-Party. Натискання (Jump/Interact/Throw) накопичуються в Update
    /// і віддаються один раз через Consume*, бо мережевий тік (OnInput) не збігається з кадрами.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        [SerializeField] private PlayerInput _playerInput;
        [SerializeField] private bool _persistAcrossScenes = true;

        private InputAction _move;
        private InputAction _jump;
        private InputAction _sprint;
        private InputAction _silentWalk;
        private InputAction _interact;
        private InputAction _throw;

        private bool _jumpPending;
        private bool _interactPending;
        private bool _throwPending;

        private static InputReader _instance;
        private static bool _isInputLocked;

        private static bool IsActive => _instance != null && !_isInputLocked;

        public static Vector2 Move => IsActive ? _instance._move.ReadValue<Vector2>() : Vector2.zero;
        public static bool SprintHeld => IsActive && _instance._sprint.IsPressed();
        public static bool SilentWalkHeld => IsActive && _instance._silentWalk.IsPressed();

        // Пауза, меню, діалоги: поки true, інпут геймплею нульовий
        public static bool IsInputLocked
        {
            get => _isInputLocked;
            set
            {
                if (_isInputLocked == value)
                    return;

                _isInputLocked = value;

                if (_isInputLocked && _instance != null)
                    _instance.ClearPending();
            }
        }


        public static bool ConsumeJump()
        {
            if (!IsActive)
                return false;

            bool value = _instance._jumpPending;
            _instance._jumpPending = false;
            return value;
        }


        public static bool ConsumeInteract()
        {
            if (!IsActive)
                return false;

            bool value = _instance._interactPending;
            _instance._interactPending = false;
            return value;
        }


        public static bool ConsumeThrow()
        {
            if (!IsActive)
                return false;

            bool value = _instance._throwPending;
            _instance._throwPending = false;
            return value;
        }


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _isInputLocked = false;
        }


        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;

            if (_persistAcrossScenes)
                DontDestroyOnLoad(transform.root.gameObject);

            InputActionAsset actions = _playerInput.actions;
            _move = actions.FindAction("Move", throwIfNotFound: true);
            _jump = actions.FindAction("Jump", throwIfNotFound: true);
            _sprint = actions.FindAction("Sprint", throwIfNotFound: true);
            _silentWalk = actions.FindAction("SilentWalk", throwIfNotFound: true);
            _interact = actions.FindAction("Interact", throwIfNotFound: true);
            _throw = actions.FindAction("Throw", throwIfNotFound: true);
        }


        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }


        private void Update()
        {
            if (_isInputLocked)
                return;

            if (_jump.WasPressedThisFrame())
                _jumpPending = true;

            if (_interact.WasPressedThisFrame())
                _interactPending = true;

            if (_throw.WasPressedThisFrame())
                _throwPending = true;
        }


        private void ClearPending()
        {
            _jumpPending = false;
            _interactPending = false;
            _throwPending = false;
        }
    }
}
