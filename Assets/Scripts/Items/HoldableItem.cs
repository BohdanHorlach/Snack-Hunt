using Fusion;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Предмет, який можна підняти двома руками. Висить на корені мережевого префаба предмета.
    /// Мережевий стан один: IsHeld (хост вирішує, клієнти лише показують).
    /// Позицію предмета в руках задає PlayerCarrier через FollowPoint, поки предмет піднятий.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class HoldableItem : NetworkBehaviour
    {
        [SerializeField] private Rigidbody _rigidbody;

        [Tooltip("Дочірній Transform: яка точка предмета має збігтися з точкою тримання на персонажі. " +
                 "Позиція і поворот цього об'єкта = як предмет лежить у руках. Якщо порожньо, береться корінь.")]
        [SerializeField] private Transform _holdPivot;

        [Tooltip("Куди ставити ліву руку (IK-ціль). Дочірній Transform предмета.")]
        [SerializeField] private Transform _leftHandGrip;

        [Tooltip("Куди ставити праву руку (IK-ціль). Дочірній Transform предмета.")]
        [SerializeField] private Transform _rightHandGrip;

        private Collider[] _colliders;
        private Vector3 _pivotLocalPosition;
        private Quaternion _pivotLocalRotation = Quaternion.identity;
        private bool _visualHeld;
        private bool _hasAppliedVisual;

        [Networked] public NetworkBool IsHeld { get; private set; }

        public Transform LeftHandGrip => _leftHandGrip;
        public Transform RightHandGrip => _rightHandGrip;


        private void Reset()
        {
            _rigidbody = GetComponent<Rigidbody>();
        }


        private void Awake()
        {
            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            // колайдери, які треба вимикати в руках (тригери не чіпаємо)
            _colliders = System.Array.FindAll(
                GetComponentsInChildren<Collider>(true),
                c => !c.isTrigger);

            // поза хвату в локальних координатах кореня: рахуємо один раз
            if (_holdPivot != null)
            {
                _pivotLocalPosition = transform.InverseTransformPoint(_holdPivot.position);
                _pivotLocalRotation = Quaternion.Inverse(transform.rotation) * _holdPivot.rotation;
            }
        }


        // Тільки StateAuthority (хост). Викликає PlayerCarrier.
        public void ServerSetHeld(bool held)
        {
            if (!Object.HasStateAuthority)
                return;

            IsHeld = held;

            if (held)
            {
                // швидкості обнуляємо до переходу в kinematic, інакше Unity лається
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.isKinematic = true;
            }
            else
            {
                _rigidbody.isKinematic = false;
            }

            ApplyVisualState(held);
        }


        // Викликається кожен кадр з PlayerCarrier на всіх клієнтах, поки предмет піднятий
        public void FollowPoint(Transform point)
        {
            Quaternion rotation = point.rotation * Quaternion.Inverse(_pivotLocalRotation);
            Vector3 position = point.position
                               - rotation * Vector3.Scale(_pivotLocalPosition, transform.lossyScale);

            transform.SetPositionAndRotation(position, rotation);

            // на хості синхронізуємо ще й Rigidbody, щоб NetworkRigidbody не повернув предмет назад
            if (Object.HasStateAuthority)
            {
                _rigidbody.position = position;
                _rigidbody.rotation = rotation;
            }
        }


        private void LateUpdate()
        {
            // [Networked]-властивості доступні лише після Spawned
            if (Object == null || !Object.IsValid)
                return;

            // клієнти й ті, хто зайшов пізніше, підхоплюють стан тут, без ChangeDetector
            if (!_hasAppliedVisual || _visualHeld != IsHeld)
                ApplyVisualState(IsHeld);
        }


        private void ApplyVisualState(bool held)
        {
            _visualHeld = held;
            _hasAppliedVisual = true;

            foreach (Collider col in _colliders)
                col.enabled = !held;
        }
    }
}
