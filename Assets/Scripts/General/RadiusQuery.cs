using System;
using UnityEngine;


namespace Assets.Scripts.General
{
    /// <summary>
    /// Налаштування пошуку в радіусі: звідки, на яку відстань і по яких шарах.
    /// Лише дані, без логіки пошуку (її робить RadiusSearcher). Показується в інспекторі однією групою.
    /// </summary>
    [Serializable]
    public class RadiusQuery
    {
        [Tooltip("Центр пошуку (зазвичай порожній об'єкт перед персонажем).")]
        [SerializeField] private Transform _origin;

        [SerializeField, Min(0.1f)] private float _radius = 1.2f;
        [SerializeField] private LayerMask _mask = ~0;

        public Vector3 Origin => _origin.position;
        public float Radius => _radius;
        public LayerMask Mask => _mask;
    }
}
