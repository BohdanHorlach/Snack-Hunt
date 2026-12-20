using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Те, що HoldableItem хоче знати про своїх тримачів, не знаючи про мережу.
    /// Реалізує HoldableItemSync; підміняється заглушкою в тестах.
    /// </summary>
    public interface IHoldState
    {
        /// <summary>Скільки слотів зайнято зараз.</summary>
        int HolderCount { get; }

        /// <summary>Чи набралося тримачів, щоб предмет справді їхав у руках (а не лежав зачепленим).</summary>
        bool IsLifted { get; }

        /// <summary>
        /// Важкий предмет несе один носій на спині: рук менше, ніж RequiredHolders,
        /// але персонаж це вміє. Впливає на швидкість і на те, до якої точки кріпиться предмет.
        /// </summary>
        bool IsSoloLift { get; }

        bool HasFreeSlot { get; }

        bool IsSlotFree(int slot);

        /// <summary>
        /// Збирає напрямки руху інших тримачів (крім excludeSlot) у буфер. Повертає скільки записав.
        /// Потрібне для узгодження руху групи.
        /// </summary>
        int CollectHolderIntents(Vector2[] buffer, int excludeSlot);
    }
}
