using System;
using UnityEngine;


namespace Assets.Scripts.General
{
    /// <summary>
    /// Звичайний (не MonoBehaviour) клас пошуку компонентів у радіусі навколо точки.
    /// Без стану між викликами, окрім внутрішнього буфера, тож без алокацій.
    /// Нічого не знає ні про гравця, ні про предмети, ні про мережу: підходить для підняття,
    /// підказок "натисни E", пошуку цілей і т.д.
    /// </summary>
    public class RadiusSearcher
    {
        private readonly Collider[] _buffer;


        public RadiusSearcher(int capacity = 16)
        {
            if (capacity < 1)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            _buffer = new Collider[capacity];
        }


        /// <summary>Те саме, але параметри пошуку беруться з налаштувань, які задано в інспекторі.</summary>
        public bool TryFindClosest<T>(
            RadiusQuery query,
            out T result,
            Func<T, bool> filter = null) where T : Component
        {
            return TryFindClosest(query.Origin, query.Radius, query.Mask, out result, filter);
        }


        /// <summary>
        /// Шукає найближчий компонент T серед колайдерів у радіусі. T береться з самого колайдера
        /// або з його батьків. filter (необов'язковий) відсіює непридатні, наприклад уже зайняті предмети;
        /// для нуля алокацій передавай лямбду без захоплення змінних.
        /// </summary>
        public bool TryFindClosest<T>(
            Vector3 origin,
            float radius,
            LayerMask mask,
            out T result,
            Func<T, bool> filter = null) where T : Component
        {
            int count = Physics.OverlapSphereNonAlloc(
                origin, radius, _buffer, mask, QueryTriggerInteraction.Ignore);

            result = null;
            float bestSqrDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider hit = _buffer[i];
                T candidate = hit.GetComponentInParent<T>();

                if (candidate == null)
                    continue;

                if (filter != null && !filter(candidate))
                    continue;

                // відстань до найближчої точки меж колайдера, а не до центру предмета:
                // інакше великий предмет "програє" малому, який лежить далі, але ближче до краю
                float sqrDistance = (hit.bounds.ClosestPoint(origin) - origin).sqrMagnitude;

                if (sqrDistance < bestSqrDistance)
                {
                    bestSqrDistance = sqrDistance;
                    result = candidate;
                }
            }

            return result != null;
        }
    }
}
