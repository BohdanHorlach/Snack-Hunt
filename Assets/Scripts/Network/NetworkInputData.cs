using Assets.Scripts.Player.Controls;
using Fusion;
using UnityEngine;


namespace Assets.Scripts.Network
{
    // Біти кнопок у NetworkButtons. Порядок не міняти без потреби: це індекси бітів
    public enum PlayerButton
    {
        Jump,
        Sprint,
        SilentWalk,
        Interact,
        Throw
    }


    public struct NetworkInputData : INetworkInput
    {
        // XZ у світових координатах, відносно камери клієнта (камера існує тільки локально)
        public Vector2 MoveWorld;
        public NetworkButtons Buttons;


        // previous: кнопки з попереднього тіку, потрібні, щоб відрізнити "натиснуто" від "утримується"
        public PlayerInputFrame ToFrame(NetworkButtons previous)
        {
            NetworkButtons pressed = Buttons.GetPressed(previous);
            bool silentWalkHeld = Buttons.IsSet(PlayerButton.SilentWalk);

            return new PlayerInputFrame
            {
                // хост не довіряє клієнту: швидше за максимальну довжину 1 не пустимо
                MoveWorld = Vector2.ClampMagnitude(MoveWorld, 1f),
                SprintHeld = Buttons.IsSet(PlayerButton.Sprint),
                SilentWalkHeld = silentWalkHeld,
                // під час тихої ходьби стрибок глушимо тут, на вході в симуляцію:
                // правило діє одразу для всіх станів руху, і його не обійти з клієнта
                JumpPressed = pressed.IsSet(PlayerButton.Jump) && !silentWalkHeld,
                InteractPressed = pressed.IsSet(PlayerButton.Interact),
                ThrowPressed = pressed.IsSet(PlayerButton.Throw)
            };
        }
    }
}
