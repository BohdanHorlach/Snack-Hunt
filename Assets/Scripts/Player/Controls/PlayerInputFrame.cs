using UnityEngine;


namespace Assets.Scripts.Player.Controls
{
    /// <summary>
    /// Введення одного тіку у "чистому" вигляді, без залежності від Fusion.
    /// Його отримує медіатор руху; мережевий шар лише перетворює NetworkInputData на цю структуру.
    /// </summary>
    public struct PlayerInputFrame
    {
        // XZ у світових координатах, вже відносно камери, довжина <= 1
        public Vector2 MoveWorld;

        public bool SprintHeld;
        public bool SilentWalkHeld;

        public bool JumpPressed;
        public bool InteractPressed;
        public bool ThrowPressed;

        public Vector3 MoveVector => new Vector3(MoveWorld.x, 0f, MoveWorld.y);
    }
}
