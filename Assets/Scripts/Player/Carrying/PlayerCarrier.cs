using Assets.Scripts.General;
using Assets.Scripts.Items;
using Assets.Scripts.Network;
using Fusion;
using UnityEngine;


namespace Assets.Scripts.Player.Carrying
{
    /// <summary>
    /// Підняття/скидання предметів двома руками.
    ///
    /// Мережа: рішення (взяти/кинути) приймає лише StateAuthority (хост) у FixedUpdateNetwork
    /// за Interact із NetworkInputData. Синхронізується одне значення, HeldItemId.
    /// Усе візуальне (позиція предмета, IK рук) кожен клієнт робить сам
    /// у LateUpdate за цим значенням, тому пізні гравці теж бачать правильну картину.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PlayerCarrier : NetworkBehaviour
    {
        [Header("Підняття (рішення хоста)")]
        [SerializeField] private RadiusQuery _pickupQuery;

        [Header("Тримання (візуал на всіх клієнтах)")]
        [Tooltip("Точка на персонажі, у яку потрапляє HoldPivot предмета. " +
                 "Став її дитиною моделі (не фізичного кореня), щоб вона рухалась разом з анімацією.")]
        [SerializeField] private Transform _holdPoint;
        [SerializeField] private HandIK _leftHand;
        [SerializeField] private HandIK _rightHand;

        private RadiusSearcher _searcher;

        private NetworkId _visualItemId;
        private HoldableItem _visualItem;

        [Networked] private NetworkId HeldItemId { get; set; }
        [Networked] private NetworkButtons ButtonsPrevious { get; set; }

        public bool IsCarrying => HeldItemId.IsValid;


        // Залежність можна підмінити ззовні (контейнер, тести); якщо не задана, береться за замовчуванням
        public void SetSearcher(RadiusSearcher searcher)
        {
            _searcher = searcher;
        }


        private void Awake()
        {
            _searcher ??= new RadiusSearcher();
        }


        // ---------- Рішення (тільки хост) ----------

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority)
                return;

            if (!GetInput(out NetworkInputData input))
                input = default;

            // "натиснуто цього тіку" = біт є зараз і не було в попередньому тіку
            NetworkButtons pressed = input.Buttons.GetPressed(ButtonsPrevious);
            ButtonsPrevious = input.Buttons;

            if (!pressed.IsSet(PlayerButton.Interact))
                return;

            if (IsCarrying)
                Drop();
            else
                TryPickUp();
        }


        private void TryPickUp()
        {
            // предмет, який уже тримає інший гравець, брати не можна
            bool found = _searcher.TryFindClosest(
                _pickupQuery,
                out HoldableItem item,
                static candidate => !candidate.IsHeld);

            if (!found)
                return;

            item.ServerSetHeld(true);
            HeldItemId = item.Object.Id;
        }


        private void Drop()
        {
            ReleaseHeld(Runner);
        }


        private void ReleaseHeld(NetworkRunner runner)
        {
            if (HeldItemId.IsValid
                && runner.TryFindObject(HeldItemId, out NetworkObject itemObject)
                && itemObject.TryGetComponent(out HoldableItem item))
            {
                item.ServerSetHeld(false);
            }

            HeldItemId = default;
        }


        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            // гравець вийшов з предметом: хост його відпускає, інакше предмет лишиться "в руках" назавжди
            if (hasState && Object.HasStateAuthority)
                ReleaseHeld(runner);
        }


        // ---------- Візуал (усі клієнти) ----------

        private void LateUpdate()
        {
            if (Object == null || !Object.IsValid)
                return;

            NetworkId id = HeldItemId;

            if (!id.Equals(_visualItemId) && !TryChangeVisualItem(id))
                return; // предмет ще не з'явився на цьому клієнті, повторимо в наступному кадрі

            if (_visualItem != null)
                _visualItem.FollowPoint(_holdPoint);
        }


        private bool TryChangeVisualItem(NetworkId id)
        {
            HoldableItem newItem = null;

            if (id.IsValid)
            {
                // пізній клієнт: об'єкт предмета може з'явитися на кілька кадрів пізніше за стан
                if (!Runner.TryFindObject(id, out NetworkObject itemObject)
                    || !itemObject.TryGetComponent(out newItem))
                    return false;
            }

            _visualItem = newItem;
            _visualItemId = id;

            if (newItem != null)
            {
                _leftHand.Grab(newItem.LeftHandGrip);
                _rightHand.Grab(newItem.RightHandGrip);
            }
            else
            {
                _leftHand.Release();
                _rightHand.Release();
            }

            return true;
        }
    }
}
