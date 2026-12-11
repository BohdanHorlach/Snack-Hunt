using Assets.Scripts.Player.Controls;
using UnityEngine;


namespace Assets.Scripts.Network
{
    /// <summary>
    /// Збирає NetworkInputData з локального InputReader. Тут і береться напрямок відносно камери:
    /// на площину землі (схил) його проєктує вже стан руху на хості.
    /// </summary>
    public static class LocalInputSampler
    {
        public static NetworkInputData Sample()
        {
            var data = new NetworkInputData();

            Vector2 raw = Vector2.ClampMagnitude(InputReader.Move, 1f);

            Camera cam = Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;

            Vector3 world = Quaternion.Euler(0f, yaw, 0f) * new Vector3(raw.x, 0f, raw.y);
            data.MoveWorld = new Vector2(world.x, world.z);

            data.Buttons.Set(PlayerButton.Sprint, InputReader.SprintHeld);
            data.Buttons.Set(PlayerButton.SilentWalk, InputReader.SilentWalkHeld);
            data.Buttons.Set(PlayerButton.Jump, InputReader.ConsumeJump());
            data.Buttons.Set(PlayerButton.Interact, InputReader.ConsumeInteract());
            data.Buttons.Set(PlayerButton.Throw, InputReader.ConsumeThrow());

            return data;
        }
    }
}
