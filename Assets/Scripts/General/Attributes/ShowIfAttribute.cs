using UnityEngine;


namespace Assets.Scripts.General.Attributes
{
    /// <summary>
    /// Показує поле в інспекторі лише коли сусіднє bool-поле увімкнене.
    /// Сусіднє - тобто в тому самому класі або в тій самій структурі, що й саме поле.
    ///
    /// Нічого не змінює в серіалізації: приховане поле далі зберігається і працює,
    /// просто не захаращує інспектор, коли режим вимкнений.
    /// </summary>
    public class ShowIfAttribute : PropertyAttribute
    {
        public readonly string Field;
        public readonly bool Invert;


        /// <param name="field">Ім'я bool-поля, як воно записане в коді, разом із підкресленням.</param>
        /// <param name="invert">true - показувати, навпаки, коли вимкнене.</param>
        public ShowIfAttribute(string field, bool invert = false)
        {
            Field = field;
            Invert = invert;
        }
    }
}
