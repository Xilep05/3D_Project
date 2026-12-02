using UnityEditor;
using UnityEngine;

namespace GardenWise
{
    // shared by the scene builders: they fill private [SerializeField] fields the same way the Inspector does
    public static class BuilderTools
    {
        public static void CreateFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        public static void SetReference(Object target, string field, Object value)
        {
            SerializedObject serialized;
            SerializedProperty property = FindField(target, field, out serialized);
            if (property == null) return;

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(Object target, string field, bool value)
        {
            SerializedObject serialized;
            SerializedProperty property = FindField(target, field, out serialized);
            if (property == null) return;

            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetObjectArray(Object target, string field, Object[] values)
        {
            SerializedObject serialized;
            SerializedProperty list = FindField(target, field, out serialized);
            if (list == null) return;

            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static Object GetReference(Object target, string field)
        {
            SerializedObject serialized;
            SerializedProperty property = FindField(target, field, out serialized);
            return property != null ? property.objectReferenceValue : null;
        }

        // a renamed field must not fail silently: the scene would be built with an empty reference
        private static SerializedProperty FindField(Object target, string field, out SerializedObject serialized)
        {
            serialized = null;
            if (target == null) return null;

            serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) Debug.LogWarning("Field '" + field + "' not found on " + target.GetType().Name);
            return property;
        }
    }
}
