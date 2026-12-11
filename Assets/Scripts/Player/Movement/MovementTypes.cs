namespace Assets.Scripts.Player.Movement
{
    // Профіль швидкості: впливає на швидкість, прискорення й (пізніше) на шум для охоронців
    public enum MoveMode : byte
    {
        Walk,
        Sprint,
        SilentWalk
    }


    public enum MovementStateId : byte
    {
        Grounded,
        Airborne
    }
}
