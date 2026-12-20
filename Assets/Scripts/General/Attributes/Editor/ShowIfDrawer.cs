using UnityEditor;
using UnityEngine;


namespace Assets.Scripts.General.Attributes.Editors
{
    [CustomPropertyDrawer(typeof(ShowIfAttribute))]
    public class ShowIfDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!IsVisible(property))
                return;

            // true: малюємо разом з дочірніми полями, інакше структури згортаються в порожнечу
            EditorGUI.PropertyField(position, property, label, true);
        }


        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!IsVisible(property))
                return -EditorGUIUtility.standardVerticalSpacing; // гасимо відступ, який інспектор додає після поля

            return EditorGUI.GetPropertyHeight(property, label, true);
        }


        private bool IsVisible(SerializedProperty property)
        {
            var showIf = (ShowIfAttribute)attribute;
            SerializedProperty condition = FindSibling(property, showIf.Field);

            // немає такого поля або воно не bool: краще показати, ніж мовчки сховати назавжди
            if (condition == null || condition.propertyType != SerializedPropertyType.Boolean)
                return true;

            return condition.boolValue != showIf.Invert;
        }


        // Поле поруч: той самий батьківський шлях, інша остання ланка
        private static SerializedProperty FindSibling(SerializedProperty property, string field)
        {
            string path = property.propertyPath;
            int lastDot = path.LastIndexOf('.');

            return lastDot < 0
                ? property.serializedObject.FindProperty(field)
                : property.serializedObject.FindProperty($"{path[..lastDot]}.{field}");
        }
    }
}
