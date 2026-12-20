using Assets.Scripts.Player.Controls;
using UnityEngine;


namespace Assets.Scripts.Player.Movement
{
    /// <summary>
    /// Те, що правила руху можуть перевизначити на один тік.
    /// Значення за замовчуванням означають "нічого не міняти".
    /// </summary>
    public struct MovementOverrides
    {
        /// <summary>Множник максимальної швидкості. Правила перемножуються між собою.</summary>
        public float SpeedMultiplier;

        /// <summary>
        /// Куди дивиться персонаж. Нульовий вектор = як завжди, у бік руху.
        /// Складова Y не враховується: поворот лише навколо вертикалі.
        /// </summary>
        public Vector3 FaceDirection;

        public static MovementOverrides Default => new MovementOverrides
        {
            SpeedMultiplier = 1f,
            FaceDirection = Vector3.zero
        };
    }


    /// <summary>
    /// Правило, яке втручається у введення перед симуляцією руху: перенесення вдвох,
    /// сповільнення від ваги, (пізніше) оглушення, багнюка тощо.
    /// PlayerMovementNetwork збирає всі такі компоненти з об'єкта гравця й застосовує по черзі.
    ///
    /// Викликається всередині симуляції, тож усе, на чому правило будує рішення,
    /// має бути мережевим станом: анімовані кістки й трансформи Fusion на пересимуляції
    /// не відкочує, і від них результат тіку поплив би.
    /// </summary>
    public interface IMovementModifier
    {
        void Modify(ref PlayerInputFrame input, ref MovementOverrides overrides);
    }
}
