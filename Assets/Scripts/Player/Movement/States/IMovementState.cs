using Assets.Scripts.Player.Controls;
using UnityEngine;


namespace Assets.Scripts.Player.Movement.States
{
    // Усе, що стан отримує за один тік
    public readonly struct MovementContext
    {
        public readonly PlayerInputFrame Input;
        public readonly GroundInfo Ground;
        public readonly MoveMode Mode;

        // Множник максимальної швидкості від зовнішніх правил (вага предмета тощо).
        // Прискорення навмисно не масштабуємо: інакше при множнику 0 зникло б і гальмування
        public readonly float SpeedMultiplier;

        // Куди дивитись замість напрямку руху (перенесення вдвох). Нульовий = у бік руху
        public readonly Vector3 FaceDirection;

        public readonly float DeltaTime;

        public MovementContext(
            PlayerInputFrame input,
            GroundInfo ground,
            MoveMode mode,
            float speedMultiplier,
            Vector3 faceDirection,
            float deltaTime)
        {
            Input = input;
            Ground = ground;
            Mode = mode;
            SpeedMultiplier = speedMultiplier;
            FaceDirection = faceDirection;
            DeltaTime = deltaTime;
        }


        /// <summary>
        /// Напрямок повороту на цей тік: перевизначення, якщо воно задане, інакше напрямок руху.
        /// Щоб умова не дублювалась у кожному стані.
        /// </summary>
        public Vector3 ResolveFaceDirection(Vector3 wish)
        {
            return FaceDirection.sqrMagnitude > 1e-6f ? FaceDirection : wish;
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
