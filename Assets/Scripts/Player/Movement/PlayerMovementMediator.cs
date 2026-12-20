using Assets.Scripts.Player.Controls;
using Assets.Scripts.Player.Movement.States;
using System.Collections.Generic;


namespace Assets.Scripts.Player.Movement
{
    /// <summary>
    /// Приймає введення за тік, вибирає режим (Walk/Sprint/SilentWalk), ганяє стейт-машину
    /// і віддає дані стану, який керує PlayerMotor. Про Fusion нічого не знає.
    /// </summary>
    public class PlayerMovementMediator
    {
        private readonly PlayerMotor _motor;
        private readonly Dictionary<MovementStateId, IMovementState> _states;
        private IMovementState _current;

        public MovementStateId StateId => _current.Id;
        public MoveMode Mode { get; private set; }
        public bool Jumped { get; private set; }


        public PlayerMovementMediator(PlayerMotor motor)
        {
            _motor = motor;

            _states = new Dictionary<MovementStateId, IMovementState>
            {
                { MovementStateId.Grounded, new GroundedState(motor) },
                { MovementStateId.Airborne, new AirborneState(motor) }
            };

            // на спавні вважаємо, що в повітрі; перший тік сам перейде в Grounded, якщо під ногами земля
            _current = _states[MovementStateId.Airborne];
            _current.Enter();
        }


        // Відновлює стан із мережі: при передбаченні/пересимуляції Fusion відкочує [Networked] значення,
        // а стан медіатора має збігатися з ними на початку кожного тіку. Стани без власних даних,
        // тому Enter/Exit тут не викликаємо.
        public void ForceState(MovementStateId id)
        {
            _current = _states[id];
        }


        public void Tick(in PlayerInputFrame input, in MovementOverrides overrides, float deltaTime)
        {
            int jumpsBefore = _motor.JumpCount;
            GroundInfo ground = _motor.ProbeGround();
            Mode = ResolveMode(input);

            var context = new MovementContext(
                input, ground, Mode, overrides.SpeedMultiplier, overrides.FaceDirection, deltaTime);
            MovementStateId next = _current.Tick(context);
            Jumped = _motor.JumpCount != jumpsBefore;

            if (next != _current.Id)
                SwitchTo(next);
        }


        private static MoveMode ResolveMode(in PlayerInputFrame input)
        {
            if (input.SilentWalkHeld)
                return MoveMode.SilentWalk;

            if (input.SprintHeld)
                return MoveMode.Sprint;

            return MoveMode.Walk;
        }


        private void SwitchTo(MovementStateId next)
        {
            _current.Exit();
            _current = _states[next];
            _current.Enter();
        }
    }
}
