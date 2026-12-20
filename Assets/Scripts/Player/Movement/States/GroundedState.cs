using UnityEngine;


namespace Assets.Scripts.Player.Movement.States
{
    public class GroundedState : IMovementState
    {
        private readonly PlayerMotor _motor;

        public MovementStateId Id => MovementStateId.Grounded;


        public GroundedState(PlayerMotor motor)
        {
            _motor = motor;
        }


        public void Enter() { }


        public void Exit() { }


        public MovementStateId Tick(in MovementContext context)
        {
            // зійшли з краю або схил занадто крутий
            if (!context.Ground.IsWalkable)
                return MovementStateId.Airborne;

            MovementConfig config = _motor.Config;
            SpeedProfile profile = config.GetProfile(context.Mode);
            float maxSpeed = profile.MaxSpeed * context.SpeedMultiplier;

            Vector3 wish = Vector3.ClampMagnitude(context.Input.MoveVector, 1f);

            // напрямок від камери проєктуємо на площину під ногами, щоб йти вздовж схилу, а не в нього
            Vector3 alongGround = Vector3.ProjectOnPlane(wish, context.Ground.Normal);
            alongGround = alongGround.sqrMagnitude > 0.000001f
                ? alongGround.normalized * wish.magnitude
                : Vector3.zero;

            _motor.Accelerate(alongGround * maxSpeed, profile.Acceleration, context.DeltaTime, context.Ground.Normal);
            _motor.FaceDirection(context.ResolveFaceDirection(wish), context.DeltaTime);

            if (context.Input.JumpPressed)
            {
                _motor.Jump(config.JumpSpeed);
                return MovementStateId.Airborne;
            }

            _motor.ApplyGroundGravity(context.Ground.Normal);
            return Id;
        }
    }
}
