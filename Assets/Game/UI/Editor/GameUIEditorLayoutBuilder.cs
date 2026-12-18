using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI.Editor
{
    /// <summary>
    /// Добавляет в сцену редактируемые фоны интерфейса, связанные с игровыми панелями.
    /// </summary>
    public static class GameUIEditorLayoutBuilder
    {
        private const string ThemePath = "Assets/Art/UI/GameUITheme.asset";

        /// <summary>
        /// Создаёт макет в открытой сцене, оставляя сохранение под контролем редактора.
        /// </summary>
        [MenuItem("Tools/Paint Savior/Create UI Layout Preview")]
        public static void CreateInOpenScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            {
                Debug.LogError("Сначала открой и сохрани нужную сцену.");
                return;
            }

            if (Object.FindFirstObjectByType<GameUIEditorLayout>() != null)
            {
                Debug.Log("В этой сцене уже есть UI Layout Preview.");
                return;
            }

            GameUITheme theme = AssetDatabase.LoadAssetAtPath<GameUITheme>(ThemePath);
            if (theme == null)
            {
                Debug.LogError("Не найден GameUITheme.asset в папке Art/UI.");
                return;
            }

            GameObject root = new GameObject("UI Layout Preview", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GameUIEditorLayout));
            Undo.RegisterCreatedObjectUndo(root, "Create UI layout preview");
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            TaskTabUI taskUI = Object.FindFirstObjectByType<TaskTabUI>();
            TutorialHintPanelUI hintUI = Object.FindFirstObjectByType<TutorialHintPanelUI>();
            CraftUI craftUI = Object.FindFirstObjectByType<CraftUI>();
            MailPanelUI mailUI = Object.FindFirstObjectByType<MailPanelUI>();

            RectTransform tasks = MakePanel(root.transform, "Tasks — move and resize",
                theme.tasks, new Vector2(0f, 1f), new Vector2(0f, 1f),
                ReadVector(taskUI, "panelSize", new Vector2(360f, 450f)),
                ReadVector(taskUI, "panelOffset", new Vector2(20f, -20f)));
            Vector2 hintOffset = ReadVector(hintUI, "panelOffset", new Vector2(-24f, 24f));
            RectTransform hintSmall = MakePanel(root.transform, "Hint short — move and resize",
                theme.hintSmall, new Vector2(1f, 0f), new Vector2(1f, 0f),
                ReadVector(hintUI, "panelSize", new Vector2(440f, 300f)), hintOffset);
            RectTransform hintLarge = MakePanel(root.transform, "Hint long — move and resize",
                theme.hintLarge, new Vector2(1f, 0f), new Vector2(1f, 0f),
                ReadVector(hintUI, "largePanelSize", new Vector2(440f, 470f)), hintOffset);
            RectTransform crafting = MakePanel(root.transform, "Crafting — move and resize",
                theme.crafting, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                ReadVector(craftUI, "panelSize", new Vector2(900f, 560f)),
                ReadVector(craftUI, "panelPosition", Vector2.zero));
            Vector2 letterPosition = ReadVector(mailUI, "panelPosition", new Vector2(190f, 0f));
            RectTransform mailList = MakePanel(root.transform, "Mail list — move and resize",
                theme.mailList, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                ReadVector(mailUI, "listPanelSize", new Vector2(320f, 590f)),
                letterPosition + ReadVector(mailUI, "listPosition", new Vector2(-510f, 0f)));
            RectTransform letter = MakePanel(root.transform, "Letter — move and resize",
                theme.letter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                ReadVector(mailUI, "panelSize", new Vector2(650f, 530f)), letterPosition);

            root.GetComponent<GameUIEditorLayout>().Configure(canvas, tasks, hintSmall,
                hintLarge, crafting, mailList, letter);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log("UI Layout Preview создан. Переключай Visible Group и редактируй RectTransform панелей.");
        }

        /// <summary>
        /// Открывает тестовую сцену и создаёт тот же макет при однократной настройке проекта.
        /// </summary>
        public static void CreateInLevelCodeTest()
        {
            Scene scene = EditorSceneManager.OpenScene(
                "Assets/Scenes/LevelCodeTest.unity", OpenSceneMode.Single);
            CreateInOpenScene();
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// Создаёт видимую картинку с якорями, соответствующими игровому окну.
        /// </summary>
        private static RectTransform MakePanel(Transform parent, string name, Sprite sprite,
            Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Image image = panel.GetComponent<Image>();
            GameUITheme.Apply(image, sprite);
            image.raycastTarget = false;
            return rect;
        }

        /// <summary>
        /// Берёт текущий параметр окна из сцены или использует его исходное положение.
        /// </summary>
        private static Vector2 ReadVector(Object component, string field, Vector2 fallback)
        {
            if (component == null) return fallback;
            SerializedProperty property = new SerializedObject(component).FindProperty(field);
            return property != null ? property.vector2Value : fallback;
        }
    }
}
