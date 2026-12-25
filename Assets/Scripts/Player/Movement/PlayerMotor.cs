using UnityEngine;


namespace Assets.Scripts.Player.Movement
{
    public readonly struct GroundInfo
    {
        public readonly bool HasGround;      // під ногами щось є
        public readonly bool IsWalkable;     // і нахил не перевищує MaxSlopeAngle
        public readonly Vector3 Normal;
        public readonly float SlopeAngle;

        public GroundInfo(bool hasGround, bool isWalkable, Vector3 normal, float slopeAngle)
        {
            HasGround = hasGround;
            IsWalkable = isWalkable;
            Normal = normal;
            SlopeAngle = slopeAngle;
        }

        public static GroundInfo None => new GroundInfo(false, false, Vector3.up, 0f);
    }


    /// <summary>
    /// Виконавець руху: єдине місце, яке чіпає Rigidbody. Нічого не знає ні про мережу, ні про введення.
    /// Рух робиться силами (прискорення до цільової швидкості), а не виставленням velocity,
    /// тому фізика (поштовхи, інерція) лишається живою.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private Rigidbody _body;
        [SerializeField] private CapsuleCollider _capsule;
        [SerializeField] private MovementConfig _config;

        public MovementConfig Config => _config;
        public Vector3 Velocity => _body.linearVelocity;
        public int JumpCount { get; private set; }

        // Капсула, якою міряється земля: при присіданні її міняє PlayerCrouchColliders
        public CapsuleCollider Capsule => _capsule;


        private void Reset()
        {
            _body = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
        }


        private void Awake()
        {
            if (_body == null)
                _body = GetComponent<Rigidbody>();

            if (_capsule == null)
                _capsule = GetComponent<CapsuleCollider>();

            // гравітацію додаємо самі, щоб на схилах вона діяла вздовж нормалі
            _body.useGravity = false;

            if (_config != null && _config.FreezeTilt)
                _body.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }


        /// <summary>
        /// Міняє активну капсулу (присідання). Усе, що залежить від габаритів
        /// (зондування землі), далі рахується по ній.
        /// </summary>
        public void SetCapsule(CapsuleCollider capsule)
        {
            if (capsule != null)
                _capsule = capsule;
        }


        public GroundInfo ProbeGround()
        {
            float radius = _capsule.radius * _config.GroundProbeRadiusScale;
            Vector3 origin = transform.TransformPoint(_capsule.center);
            float distance = _capsule.height * 0.5f - radius + _config.GroundProbeDistance;

            bool hasHit = Physics.SphereCast(
                origin,
                radius,
                Vector3.down,
                out RaycastHit hit,
                distance,
                _config.GroundMask,
                QueryTriggerInteraction.Ignore);

            if (!hasHit)
                return GroundInfo.None;

            float angle = Vector3.Angle(hit.normal, Vector3.up);
            return new GroundInfo(true, angle <= _config.MaxSlopeAngle, hit.normal, angle);
        }


        // Додає прискорення, яке тягне поточну швидкість (у площині planeNormal) до цільової.
        // Це й замінює тертя: гальмування і розгін контролюються лише maxAcceleration.
        public void Accelerate(Vector3 targetVelocity, float maxAcceleration, float deltaTime, Vector3 planeNormal)
        {
            if (deltaTime <= 0f)
                return;

            Vector3 current = Vector3.ProjectOnPlane(_body.linearVelocity, planeNormal);
            Vector3 acceleration = Vector3.ClampMagnitude((targetVelocity - current) / deltaTime, maxAcceleration);

            _body.AddForce(acceleration, ForceMode.Acceleration);
        }


        // Звичайна гравітація (у повітрі)
        public void ApplyGravity(float multiplier = 1f)
        {
            _body.AddForce(Physics.gravity * (_config.GravityScale * multiplier), ForceMode.Acceleration);
        }


        // Гравітація вздовж -normal на землі: немає складової вздовж схилу, тож персонаж не сповзає, коли стоїть
        public void ApplyGroundGravity(Vector3 groundNormal)
        {
            float strength = Physics.gravity.magnitude * _config.GravityScale;
            _body.AddForce(-groundNormal * strength, ForceMode.Acceleration);
        }


        public void Jump(float speed)
        {
            JumpCount++;
            Vector3 velocity = _body.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, 0f);
            _body.linearVelocity = velocity + Vector3.up * speed;
        }


        public void FaceDirection(Vector3 direction, float deltaTime)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
                return;

            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            _body.MoveRotation(Quaternion.RotateTowards(_body.rotation, target, _config.TurnSpeed * deltaTime));
        }
    }
}
