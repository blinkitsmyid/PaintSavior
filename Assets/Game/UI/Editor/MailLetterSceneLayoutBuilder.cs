using Game.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI.Editor
{
    /// <summary>
    /// Однократно добавляет редактируемое содержимое в существующий макет письма.
    /// </summary>
    public static class MailLetterSceneLayoutBuilder
    {
        /// <summary>
        /// Подготавливает открытый тестовый уровень после компиляции и при открытии сцены.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.delayCall += InstallInTestScene;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        /// <summary>
        /// Откладывает добавление макета до завершения загрузки сцены.
        /// </summary>
        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += InstallInTestScene;
        }

        /// <summary>
        /// Добавляет содержимое только в LevelCodeTest и только при отсутствии готового макета.
        /// </summary>
        private static void InstallInTestScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (SceneManager.GetActiveScene().path == "Assets/Scenes/LevelCodeTest.unity") CreateInOpenScene();
        }

        /// <summary>
        /// Создаёт сохраняемые элементы письма без замены сцены и существующих фонов.
        /// </summary>
        [MenuItem("Tools/Paint Savior/Create Editable Letter Layout")]
        public static void CreateInOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameUIEditorLayout preview = Object.FindFirstObjectByType<GameUIEditorLayout>();
            MailPanelUI source = Object.FindFirstObjectByType<MailPanelUI>();
            MailLetter letter = AssetDatabase.LoadAssetAtPath<MailLetter>("Assets/Prefabs/MailLetter.asset");
            if (preview == null || preview.Letter == null || source == null || letter == null) return;
            if (preview.Letter.GetComponent<MailLetterSceneLayout>() != null) return;
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create editable letter layout");
            MailLetterSceneLayout layout = Undo.AddComponent<MailLetterSceneLayout>(preview.Letter.gameObject);
            layout.source = source;
            layout.previewLetter = letter;
            GameObject temporary = new GameObject("Letter layout builder");
            temporary.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                MailPanelUI renderer = temporary.AddComponent<MailPanelUI>();
                EditorUtility.CopySerialized(source, renderer);
                renderer.CreateScenePreview(layout);
                foreach (Transform child in preview.Letter)
                    Undo.RegisterCreatedObjectUndo(child.gameObject, "Create letter element");
                EditorUtility.SetDirty(layout);
                SerializedObject settings = new SerializedObject(preview);
                Undo.RecordObject(preview, "Show mail preview");
                settings.FindProperty("visibleGroup").enumValueIndex = (int)GameUIEditorLayout.PreviewGroup.Mail;
                settings.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(preview.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log("Макет письма готов: UI Layout Preview / Letter. После настройки сохрани сцену (Ctrl+S).", layout);
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }
    }
}
