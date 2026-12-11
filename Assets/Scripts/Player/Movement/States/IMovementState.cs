using Assets.Scripts.Player.Controls;


namespace Assets.Scripts.Player.Movement.States
{
    // Усе, що стан отримує за один тік
    public readonly struct MovementContext
    {
        public readonly PlayerInputFrame Input;
        public readonly GroundInfo Ground;
        public readonly MoveMode Mode;
        public readonly float DeltaTime;

        public MovementContext(PlayerInputFrame input, GroundInfo ground, MoveMode mode, float deltaTime)
        {
            Input = input;
            Ground = ground;
            Mode = mode;
            DeltaTime = deltaTime;
        }
    }


    public interface IMovementState
    {
        MovementStateId Id { get; }

        void Enter();

        // Повертає Id стану, в якому треба бути на наступному тіку (свій Id = лишаємось)
        MovementStateId Tick(in MovementContext context);

        void Exit();
    }
}
