using Assets.Scripts.General;
using Assets.Scripts.Items;
using UnityEngine;


namespace Assets.Scripts.Player.Carrying
{
    /// <summary>
    /// Рішення "що саме хапаємо": знаходить найближчий предмет із вільним слотом
    /// і найближчий до рук слот у ньому. Звичайний клас, без мережі й без MonoBehaviour,
    /// тож підміняється в тестах і перевикористовується підказками "натисни E".
    /// </summary>
    public class GrabService
    {
        private readonly RadiusSearcher _searcher;


        public GrabService(RadiusSearcher searcher = null)
        {
            _searcher = searcher ?? new RadiusSearcher();
        }


        public bool TryFindFreeSlot(RadiusQuery query, Vector3 handsPosition, out HoldableItem item, out int slot)
        {
            slot = -1;

            // лямбда без захоплення змінних: нуль алокацій
            if (!_searcher.TryFindClosest(query, out item, static candidate => candidate.HasFreeSlot))
                return false;

            slot = item.FindClosestFreeSlot(handsPosition);
            return slot >= 0;
        }
    }
}
