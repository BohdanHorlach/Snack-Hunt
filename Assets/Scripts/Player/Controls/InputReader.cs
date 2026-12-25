using UnityEngine;
using UnityEngine.InputSystem;


namespace Assets.Scripts.Player.Controls
{
    /// <summary>
    /// Адаптер над компонентом PlayerInput: підписується на onActionTriggered
    /// (Notification Behavior = Invoke C Sharp Events) і роздає значення далі статично,
    /// у стилі Bullet-Party. PlayerInput лишається єдиним власником ассета.
    ///
    /// Натискання (Jump/Interact) накопичуються до першого Consume*,
    /// бо мережевий тік (OnInput) не збігається з кадрами.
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

        private Vector2 _moveValue;
        private bool _sprintHeld;
        private bool _silentWalkHeld;

        private bool _jumpPending;
        private bool _interactPending;

        private static InputReader _instance;
        private static bool _isInputLocked;

        private static bool IsActive => _instance != null && !_isInputLocked;

        public static Vector2 Move => IsActive ? _instance._moveValue : Vector2.zero;
        public static bool SprintHeld => IsActive && _instance._sprintHeld;
        public static bool SilentWalkHeld => IsActive && _instance._silentWalkHeld;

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

            // Саме з _playerInput.actions, а не з ассета проєкту: PlayerInput може працювати
            // з клоном, і тоді екшени оригіналу — не ті об'єкти, що приходять у колбеку
            InputActionAsset actions = _playerInput.actions;
            _move = actions.FindAction("Move", throwIfNotFound: true);
            _jump = actions.FindAction("Jump", throwIfNotFound: true);
            _sprint = actions.FindAction("Sprint", throwIfNotFound: true);
            _silentWalk = actions.FindAction("SilentWalk", throwIfNotFound: true);
            _interact = actions.FindAction("Interact", throwIfNotFound: true);
        }


        // Destroy у Awake відкладений до кінця кадру, тож OnEnable у дубліката все одно викликається:
        // звідси перевірка на _instance, щоб дублікат не підписався і не відписав чужий обробник
        private void OnEnable()
        {
            if (_instance != this)
                return;

            _playerInput.onActionTriggered += HandleAction;
        }


        private void OnDisable()
        {
            if (_instance != this)
                return;

            _playerInput.onActionTriggered -= HandleAction;
            ClearState();
        }


        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }


        /// <summary>
        /// Одна подія на всі екшени мапи, тому розкидаємо вручну. Порівнюємо посилання, а не назви:
        /// дешевше за рядки і не ламається від перейменування екшена в ассеті.
        /// </summary>
        private void HandleAction(InputAction.CallbackContext context)
        {
            InputAction action = context.action;

            // Утримання оновлюємо навіть під час блокування: інакше кнопка, відпущена в меню,
            // лишилась би "затиснутою" після повернення в гру. Блокування діє на геттерах
            if (action == _move)
            {
                if (context.performed)
                    _moveValue = context.ReadValue<Vector2>();
                else if (context.canceled)
                    _moveValue = Vector2.zero;

                return;
            }

            if (action == _sprint)
            {
                UpdateHeld(context, ref _sprintHeld);
                return;
            }

            if (action == _silentWalk)
            {
                UpdateHeld(context, ref _silentWalkHeld);
                return;
            }

            // Далі тільки разові натискання: фаза started нас не цікавить
            if (!context.performed || _isInputLocked)
                return;

            if (action == _jump)
                _jumpPending = true;
            else if (action == _interact)
                _interactPending = true;
        }


        private static void UpdateHeld(in InputAction.CallbackContext context, ref bool held)
        {
            if (context.performed)
                held = true;
            else if (context.canceled)
                held = false;
        }


        private void ClearPending()
        {
            _jumpPending = false;
            _interactPending = false;
        }


        private void ClearState()
        {
            ClearPending();

            _moveValue = Vector2.zero;
            _sprintHeld = false;
            _silentWalkHeld = false;
        }
    }
}
