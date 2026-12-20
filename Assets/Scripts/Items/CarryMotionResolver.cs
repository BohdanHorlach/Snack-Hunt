using System;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Узгодження руху кількох носіїв одного предмета (варіант "сума намірів").
    ///
    /// Рух кожного носія розкладається на дві складові відносно осі перенесення
    /// (лінії між хватами):
    ///
    /// - ВЗДОВЖ осі - спільна. Це тягнути предмет уперед чи назад по його довжині,
    ///   тут носії мусять домовитись: беремо середнє, тож один стоїть - половина швидкості,
    ///   тиснуть назустріч - нуль. Інакше один волочив би предмет крізь напарника.
    /// - ПОПЕРЕК осі - власна, нікому не передається. Це обхід по дузі, яким предмет
    ///   повертають навколо того, хто стоїть. Тому напарник не їде вбік за тобою.
    ///
    /// Саме середнє, а не сума: інакше один гравець віз би важкий предмет на повній швидкості.
    /// </summary>
    public static class CarryMotionResolver
    {
        /// <param name="axis">
        /// Вісь перенесення у площині XZ (одинична). Нульова = осі немає,
        /// тоді усереднюється весь вектор, як при одному спільному напрямку.
        /// </param>
        /// <param name="agreement">
        /// 1 - усі тягнуть уздовж осі в один бік, 0 - повністю гасять одне одного.
        /// Рахується лише по складовій уздовж осі. Для фідбеку (тряска, звук).
        /// </param>
        public static Vector2 Resolve(Vector2 own, ReadOnlySpan<Vector2> others, Vector2 axis, out float agreement)
        {
            if (axis.sqrMagnitude < 1e-6f)
                return ResolveUniform(own, others, out agreement);

            float ownAlong = Vector2.Dot(own, axis);

            // поперечна складова лишається власною і в усереднення не йде
            Vector2 ownAcross = own - axis * ownAlong;

            float sumAlong = ownAlong;
            float magnitudeSum = Mathf.Abs(ownAlong);

            for (int i = 0; i < others.Length; i++)
            {
                float along = Vector2.Dot(others[i], axis);
                sumAlong += along;
                magnitudeSum += Mathf.Abs(along);
            }

            agreement = magnitudeSum > 1e-4f ? Mathf.Abs(sumAlong) / magnitudeSum : 1f;

            return Vector2.ClampMagnitude(axis * (sumAlong / (others.Length + 1)) + ownAcross, 1f);
        }


        private static Vector2 ResolveUniform(Vector2 own, ReadOnlySpan<Vector2> others, out float agreement)
        {
            Vector2 sum = own;
            float magnitudeSum = own.magnitude;

            for (int i = 0; i < others.Length; i++)
            {
                sum += others[i];
                magnitudeSum += others[i].magnitude;
            }

            agreement = magnitudeSum > 1e-4f ? sum.magnitude / magnitudeSum : 1f;

            return Vector2.ClampMagnitude(sum / (others.Length + 1), 1f);
        }
    }
}
