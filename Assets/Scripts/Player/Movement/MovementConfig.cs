using System;
using UnityEngine;


namespace Assets.Scripts.Player.Movement
{
    [Serializable]
    public struct SpeedProfile
    {
        [Min(0f)] public float MaxSpeed;
        [Min(0f)] public float Acceleration;
    }


    /// <summary>
    /// Усі налаштування руху в одному ScriptableObject. Різним тваринам можна дати різні конфіги.
    /// Створити: Create > Snack Hunt > Movement Config.
    /// </summary>
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "Snack Hunt/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        [Header("Speed profiles (lower Acceleration = slipperier, more chaotic control)")]
        [SerializeField] private SpeedProfile _walk = new SpeedProfile { MaxSpeed = 5f, Acceleration = 22f };
        [SerializeField] private SpeedProfile _sprint = new SpeedProfile { MaxSpeed = 8f, Acceleration = 18f };
        [SerializeField] private SpeedProfile _silentWalk = new SpeedProfile { MaxSpeed = 2.5f, Acceleration = 30f };

        [Header("Air")]
        [SerializeField, Range(0f, 1f)] private float _airControl = 0.25f;
        [SerializeField, Min(0f)] private float _jumpSpeed = 6f;
        [SerializeField, Min(0f)] private float _gravityScale = 1f;
        [SerializeField, Min(1f)] private float _fallGravityMultiplier = 1.4f;

        [Header("Ground probe")]
        [SerializeField] private LayerMask _groundMask = ~0;
        [SerializeField, Range(0f, 89f)] private float _maxSlopeAngle = 50f;
        [SerializeField, Min(0f)] private float _groundProbeDistance = 0.15f;
        [SerializeField, Range(0.1f, 1f)] private float _groundProbeRadiusScale = 0.9f;

        [Header("Rotation")]
        [SerializeField, Min(0f)] private float _turnSpeed = 540f;
        [SerializeField] private bool _freezeTilt = true;

        public float AirControl => _airControl;
        public float JumpSpeed => _jumpSpeed;
        public float GravityScale => _gravityScale;
        public float FallGravityMultiplier => _fallGravityMultiplier;
        public LayerMask GroundMask => _groundMask;
        public float MaxSlopeAngle => _maxSlopeAngle;
        public float GroundProbeDistance => _groundProbeDistance;
        public float GroundProbeRadiusScale => _groundProbeRadiusScale;
        public float TurnSpeed => _turnSpeed;
        public bool FreezeTilt => _freezeTilt;


        public SpeedProfile GetProfile(MoveMode mode)
        {
            return mode switch
            {
                MoveMode.Sprint => _sprint,
                MoveMode.SilentWalk => _silentWalk,
                _ => _walk
            };
        }
    }
}
