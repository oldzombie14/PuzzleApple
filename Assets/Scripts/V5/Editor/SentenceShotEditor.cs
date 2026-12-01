using UnityEditor;

namespace PuzzleApple.V5.Editor
{
    [CustomEditor(typeof(SentenceShot))]
    public sealed class SentenceShotEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawAxis("yaw", "fixedYaw");
            DrawAxis("pitch", "fixedPitch");
            serializedObject.ApplyModifiedProperties();
        }

        void DrawAxis(string modeName, string degreesName)
        {
            var mode = serializedObject.FindProperty(modeName);
            EditorGUILayout.PropertyField(mode);
            using (new EditorGUI.DisabledScope(mode.enumValueIndex != (int)SentenceShot.Axis.Fixed))
                EditorGUILayout.PropertyField(serializedObject.FindProperty(degreesName));
        }
    }
}
