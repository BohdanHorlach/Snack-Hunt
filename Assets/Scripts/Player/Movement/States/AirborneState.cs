using UnityEngine;


namespace Assets.Scripts.Player.Movement.States
{
    public class AirborneState : IMovementState
    {
        // Поки персонаж ще летить вгору, не вважаємо його приземленим, навіть якщо проба бачить землю
        private const float REGROUND_MAX_UP_SPEED = 0.5f;

        private readonly PlayerMotor _motor;

        public MovementStateId Id => MovementStateId.Airborne;


        public AirborneState(PlayerMotor motor)
        {
            _motor = motor;
        }


        public void Enter() { }


        public void Exit() { }


        public MovementStateId Tick(in MovementContext context)
        {
            if (context.Ground.IsWalkable && _motor.Velocity.y <= REGROUND_MAX_UP_SPEED)
                return MovementStateId.Grounded;

            MovementConfig config = _motor.Config;
            SpeedProfile profile = config.GetProfile(context.Mode);
            float maxSpeed = profile.MaxSpeed * context.SpeedMultiplier;

            Vector3 wish = Vector3.ClampMagnitude(context.Input.MoveVector, 1f);

            // у повітрі керуємо тільки горизонтальною швидкістю і слабше
            _motor.Accelerate(wish * maxSpeed, profile.Acceleration * config.AirControl, context.DeltaTime, Vector3.up);
            _motor.FaceDirection(context.ResolveFaceDirection(wish), context.DeltaTime);

            float gravityMultiplier = _motor.Velocity.y < 0f ? config.FallGravityMultiplier : 1f;
            _motor.ApplyGravity(gravityMultiplier);

            return Id;
        }
    }
}
