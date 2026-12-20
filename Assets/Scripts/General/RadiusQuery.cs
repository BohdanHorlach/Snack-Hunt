using System;
using UnityEngine;


namespace Assets.Scripts.General
{
    /// <summary>
    /// Налаштування пошуку в радіусі: звідки, на яку відстань і по яких шарах.
    /// Лише дані, без логіки пошуку (її робить RadiusSearcher). Показується в інспекторі однією групою.
    /// </summary>
    [Serializable]
    public struct RadiusQuery
    {
        [Tooltip("Search origin (usually an empty object in front of the character).")]
        [SerializeField] public Transform _origin;

        [SerializeField, Min(0.1f)] public float Radius;
        [SerializeField] public LayerMask Mask;

        public Vector3 Origin => _origin.position;
    }
}
