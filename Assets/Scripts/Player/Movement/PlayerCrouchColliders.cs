using Fusion;
using UnityEngine;


namespace Assets.Scripts.Player.Movement
{
    /// <summary>
    /// Перемикає капсули гравця при присіданні (MoveMode.SilentWalk) і назад.
    /// Обидві капсули висять на кореневому об'єкті гравця, активна завжди рівно одна.
    ///
    /// Рішення береться з [Networked] Mode, а не з локального введення: Fusion відкочує його
    /// на пересимуляції, тож на хості й на клієнті-передбачувачі колайдер збігається.
    /// Через це перемикання відстає на один тік (Mode дописується в кінці FixedUpdateNetwork),
    /// що на око непомітно, зате не залежить від порядку виконання компонентів.
    /// </summary>
    [RequireComponent(typeof(PlayerMovementNetwork))]
    public class PlayerCrouchColliders : NetworkBehaviour
    {
        [SerializeField] private PlayerMovementNetwork _movement;
        [SerializeField] private PlayerMotor _motor;

        [Header("Capsules (both on this object)")]
        [SerializeField] private CapsuleCollider _standingCapsule;
        [SerializeField] private CapsuleCollider _crouchingCapsule;

        private bool _isCrouched;
        private bool _isApplied;

        public bool IsCrouched => _isCrouched;

        private bool WantsCrouch => _movement.Mode == MoveMode.SilentWalk;


        private void Reset()
        {
            _movement = GetComponent<PlayerMovementNetwork>();
            _motor = GetComponent<PlayerMotor>();
        }


        private void Awake()
        {
            if (_movement == null)
                _movement = GetComponent<PlayerMovementNetwork>();

            if (_motor == null)
                _motor = GetComponent<PlayerMotor>();

            if (_standingCapsule == null || _crouchingCapsule == null)
            {
                Debug.LogError($"{nameof(PlayerCrouchColliders)}: не задані капсули стоячи/присівши", this);
                enabled = false;
            }
        }


        // на спавні стан Mode уже прийшов із мережі: виставляємо колайдер примусово,
        // бо в сцені активною могла лишитись будь-яка з капсул
        public override void Spawned()
        {
            Apply(WantsCrouch, force: true);
        }


        // всередині симуляції: саме цей колайдер бачить фізика хоста й передбачення клієнта.
        // Проксі (чужі гравці) теж сюди заходять - Mode у них мережевий
        public override void FixedUpdateNetwork()
        {
            Apply(WantsCrouch, force: false);
        }


        private void Apply(bool crouched, bool force)
        {
            if (!force && _isApplied && crouched == _isCrouched)
                return;

            _isApplied = true;
            _isCrouched = crouched;

            CapsuleCollider active = crouched ? _crouchingCapsule : _standingCapsule;
            CapsuleCollider inactive = crouched ? _standingCapsule : _crouchingCapsule;

            // спершу вмикаємо потрібну: так гравець ніколи не лишається зовсім без колайдера
            active.enabled = true;
            inactive.enabled = false;

            // мотор міряє землю саме капсулою, тож йому треба віддати активну
            _motor.SetCapsule(active);
        }
    }
}
