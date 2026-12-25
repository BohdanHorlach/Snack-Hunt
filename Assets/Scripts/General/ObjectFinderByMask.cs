using System;
using System.Collections.Generic;
using UnityEngine;


namespace Assets.Scripts.General
{
    /// <summary>
    /// Тригер-спостерігач: тримає список об'єктів потрібних шарів, які зараз усередині колайдера.
    /// Перенесено з прототипу й доповнено списком: одного LastDetected мало, коли в зону
    /// можуть накидати кілька предметів.
    ///
    /// Навмисно нічого не вирішує сам. Події фізики у Fusion прилітають усередині тіка і
    /// повторюються на ресимуляції, тож споживач (ExtractionPoint) читає цей стан
    /// у FixedUpdateNetwork, а не діє прямо з колбека.
    ///
    /// Колайдер на цьому ж об'єкті мусить бути IsTrigger.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ObjectFinderByMask : MonoBehaviour
    {
        [SerializeField] private LayerMask _layerMask;

        private readonly List<Transform> _detected = new();

        public event Action<Transform> ObjectDetected;
        public event Action<Transform> ObjectStayed;
        public event Action<Transform> ObjectLost;

        public bool HasObjectInSpace => Detected.Count > 0;
        public Transform LastDetected => _detected.Count > 0 ? _detected[^1] : null;


        /// <summary>
        /// Усе, що зараз у зоні. Перед видачею чистить дірки: знищені об'єкти та вимкнені
        /// колайдери не завжди встигають дати OnTriggerExit.
        /// </summary>
        public IReadOnlyList<Transform> Detected
        {
            get
            {
                for (int i = _detected.Count - 1; i >= 0; i--)
                    if (_detected[i] == null || !_detected[i].gameObject.activeInHierarchy)
                        _detected.RemoveAt(i);

                return _detected;
            }
        }


        private void OnTriggerEnter(Collider other)
        {
            if (!_layerMask.Contains(other))
                return;

            Transform target = other.transform;

            if (_detected.Contains(target))
                return;

            _detected.Add(target);
            ObjectDetected?.Invoke(target);
        }


        private void OnTriggerStay(Collider other)
        {
            if (!_layerMask.Contains(other))
                return;

            // підстраховка: якщо Enter загубився (колайдер увімкнули в кадрі, коли тригер
            // уже перекривався), об'єкт усе одно потрапить у список
            if (!_detected.Contains(other.transform))
            {
                _detected.Add(other.transform);
                ObjectDetected?.Invoke(other.transform);
            }

            ObjectStayed?.Invoke(other.transform);
        }


        private void OnTriggerExit(Collider other)
        {
            if (!_layerMask.Contains(other))
                return;

            if (!_detected.Remove(other.transform))
                return;

            ObjectLost?.Invoke(other.transform);
        }


        public void Clear()
        {
            _detected.Clear();
        }
    }
}
