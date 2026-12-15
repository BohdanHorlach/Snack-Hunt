using Assets.Scripts.Player.Movement;
using UnityEngine;


namespace Assets.Scripts.Player.Animating
{
    /// <summary>
    /// Виставляє параметри Animator за [Networked]-станом руху. Нічого не симулює,
    /// тому однаково працює для свого і чужих гравців.
    /// </summary>
    public class PlayerAnimatorDriver : MonoBehaviour
    {
        private static readonly int InputId = Animator.StringToHash("Input");
        private static readonly int IsSprintingId = Animator.StringToHash("IsSprinting");
        private static readonly int IsCrouchingId = Animator.StringToHash("IsCrouching");
        private static readonly int IsGroundedId = Animator.StringToHash("IsGrounded");
        private static readonly int JumpId = Animator.StringToHash("Jump");

        [SerializeField] private Animator _animator;
        [SerializeField] private PlayerMovementNetwork _movement;
        [SerializeField] private SteppedAnimator _stepper;

        private byte _lastJumpCounter;
        private bool _synced;


        private void Reset()
        {
            _animator = GetComponentInChildren<Animator>();
            _movement = GetComponent<PlayerMovementNetwork>();
        }


        private bool IsSprinting => _movement.Mode == MoveMode.Sprint;
        private bool IsCrouching => _movement.Mode == MoveMode.SilentWalk;


        private void LateUpdate()
        {
            // [Networked]-властивості доступні лише після Spawned
            if (_movement.Object == null || !_movement.Object.IsValid)
                return;

            UpdateMovement();
            UpdateGrounded();
            UpdateJump();
        }


        private void UpdateMovement()
        {
            _animator.SetFloat(InputId, _movement.MoveStrength);
            _animator.SetBool(IsSprintingId, IsSprinting);
            _animator.SetBool(IsCrouchingId, IsCrouching);
        }


        private void UpdateGrounded()
        {
            _animator.SetBool(IsGroundedId, _movement.State == MovementStateId.Grounded);
        }


        private void UpdateJump()
        {
            byte jumpCounter = _movement.JumpCounter;

            // перший кадр лише запам'ятовуємо значення, щоб не програти стрибки, зроблені до нашого входу
            if (!_synced)
            {
                _lastJumpCounter = jumpCounter;
                _synced = true;
                return;
            }

            if (jumpCounter == _lastJumpCounter)
                return;

            _lastJumpCounter = jumpCounter;

            // з присідання переходу на стрибок немає: тригер лишився б у черзі й спрацював пізніше
            if (!IsCrouching)
            {
                _animator.SetTrigger(JumpId);
                _stepper.ForceStep();
            }
        }
    }
}
