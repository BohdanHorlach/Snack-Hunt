using UnityEngine;


namespace Assets.Scripts.General
{
    public static class LayerMaskExtensions
    {
        /// <summary>Чи входить шар об'єкта в маску.</summary>
        public static bool Contains(this LayerMask mask, GameObject target)
        {
            return ((1 << target.layer) & mask) != 0;
        }


        public static bool Contains(this LayerMask mask, Component target)
        {
            return mask.Contains(target.gameObject);
        }
    }
}
