using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class TerrainTreeBrush : EditorWindow
{
    [SerializeField] GameObject tree;
    [SerializeField] float radius = 3f, spacing = 4f;
    [SerializeField] float minScale = 0.85f, maxScale = 1.2f;
    [SerializeField] float rotationChance = 30f, maxAngle = 25f;

    GameObject[] palette;
    string[] names;
    bool painting, hasPoint;
    int undoGroup = -1, strokeControl;
    Vector3 lastPoint;
    float distanceToNext;
    readonly System.Random random = new System.Random();

    [MenuItem("Tools/Art/Terrain Tree Brush")]
    static void Open() => GetWindow<TerrainTreeBrush>("Кисть деревьев");

    void OnEnable()
    {
        palette = Enumerable.Range(1, 10)
            .Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Environment Props/Models/Tree{i}.fbx"))
            .Where(model => model).ToArray();
        names = new[] { "Своя модель / образец" }.Concat(palette.Select(model => model.name)).ToArray();
        if (!tree) tree = palette.FirstOrDefault();
        SceneView.duringSceneGui += DuringSceneGUI;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= DuringSceneGUI;
        EndStroke();
        SceneView.RepaintAll();
    }

    void OnGUI()
    {
        int index = System.Array.IndexOf(palette, tree) + 1;
        int selected = EditorGUILayout.Popup("Тип дерева", index, names);
        if (selected != index) tree = selected > 0 ? palette[selected - 1] : null;
        tree = (GameObject)EditorGUILayout.ObjectField("Модель / образец", tree, typeof(GameObject), true);
        radius = EditorGUILayout.Slider("Радиус кисти, м", radius, 0.25f, 25f);
        spacing = EditorGUILayout.Slider("Шаг вдоль мазка, м", spacing, 0.5f, 30f);
        minScale = EditorGUILayout.Slider("Мин. масштаб", minScale, 0.1f, 3f);
        maxScale = EditorGUILayout.Slider("Макс. масштаб", Mathf.Max(minScale, maxScale), minScale, 4f);
        rotationChance = EditorGUILayout.Slider("Шанс поворота, %", rotationChance, 0f, 100f);
        maxAngle = EditorGUILayout.Slider("Угол по локальной Z, ±°", maxAngle, 0f, 180f);

        bool valid = SourceAsset() != null;
        if (!valid) EditorGUILayout.HelpBox("Выберите модель, префаб или корень экземпляра префаба в сцене.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!valid || EditorApplication.isPlayingOrWillChangePlaymode))
            painting = GUILayout.Toggle(painting && valid, "Рисовать деревья", "Button");
        EditorGUILayout.HelpBox("В окне Scene ведите кистью с зажатой ЛКМ. Ctrl+Z отменяет мазок. Образец из сцены задаёт исходный размер и поворот.", MessageType.None);
    }

    GameObject SourceAsset()
    {
        if (!tree) return null;
        if (EditorUtility.IsPersistent(tree))
            return AssetDatabase.IsMainAsset(tree) && PrefabUtility.IsPartOfPrefabAsset(tree) ? tree : null;
        return PrefabUtility.IsAnyPrefabInstanceRoot(tree) ? PrefabUtility.GetCorrespondingObjectFromSource(tree) : null;
    }

    void DuringSceneGUI(SceneView view)
    {
        var e = Event.current;
        if (undoGroup >= 0 && (e.rawType == EventType.MouseUp || e.type == EventType.Ignore ||
            GUIUtility.hotControl != strokeControl))
            EndStroke();
        if (!painting || !tree || EditorApplication.isPlayingOrWillChangePlaymode || e.alt ||
            !StageUtility.GetCurrentStageHandle().Equals(StageUtility.GetMainStageHandle())) return;

        int id = GUIUtility.GetControlID(FocusType.Passive);
        var terrains = Terrain.activeTerrains;
        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!HitTerrain(terrains, ray, out var hit, out var terrain))
        {
            hasPoint = false;
            return;
        }
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
        if (e.type == EventType.Repaint)
        {
            using (new Handles.DrawingScope(new Color(0.65f, 1f, 0.25f)))
                Handles.DrawWireDisc(hit.point, hit.normal, radius);
        }

        if (e.type == EventType.MouseDown && e.button == 0 && HandleUtility.nearestControl == id && GUIUtility.hotControl == 0)
        {
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Посадить деревья");
            GUIUtility.hotControl = strokeControl = id;
            hasPoint = false;
        }
        else if (e.type != EventType.MouseDrag || e.button != 0 || undoGroup < 0) return;

        Vector3 delta = hit.point - lastPoint;
        float length = new Vector2(delta.x, delta.z).magnitude;
        if (!hasPoint)
        {
            Stamp(hit.point, terrains, terrain);
            distanceToNext = spacing;
        }
        else
        {
            for (; distanceToNext <= length && length > 0; distanceToNext += spacing)
                Stamp(lastPoint + delta * (distanceToNext / length), terrains, terrain);
            distanceToNext -= length;
        }
        lastPoint = hit.point;
        hasPoint = true;
        e.Use();
    }

    static bool HitTerrain(Terrain[] terrains, Ray ray, out RaycastHit nearest, out Terrain target)
    {
        nearest = default;
        target = null;
        float distance = float.PositiveInfinity;
        foreach (var terrain in terrains)
        {
            if (SceneVisibilityManager.instance.IsHidden(terrain.gameObject) ||
                SceneVisibilityManager.instance.IsPickingDisabled(terrain.gameObject)) continue;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider && collider.enabled && collider.Raycast(ray, out var hit, distance))
            {
                distance = hit.distance;
                nearest = hit;
                target = terrain;
            }
        }
        return target != null;
    }

    void Stamp(Vector3 center, Terrain[] terrains, Terrain centerTerrain)
    {
        float angle = (float)random.NextDouble() * 2f * Mathf.PI;
        float r = radius * Mathf.Sqrt((float)random.NextDouble());
        var point = center + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
        foreach (var terrain in terrains)
        {
            if (terrain.gameObject.scene != centerTerrain.gameObject.scene || !terrain.terrainData) continue;
            var local = point - terrain.GetPosition();
            var size = terrain.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x >= size.x || local.z >= size.z) continue;
            if (SceneVisibilityManager.instance.IsHidden(terrain.gameObject) ||
                SceneVisibilityManager.instance.IsPickingDisabled(terrain.gameObject)) continue;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (!collider || !collider.enabled) continue;
            point.y = collider.bounds.max.y + 1f;
            if (!collider.Raycast(new Ray(point, Vector3.down), out var hit, collider.bounds.size.y + 2f)) continue;

            var source = SourceAsset();
            if (!source) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, terrain.transform);
            var transform = instance.transform;
            float tilt = random.NextDouble() * 100 < rotationChance
                ? Mathf.Lerp(-maxAngle, maxAngle, (float)random.NextDouble()) : 0f;
            transform.SetPositionAndRotation(hit.point, tree.transform.rotation * Quaternion.AngleAxis(tilt, Vector3.forward));
            transform.localScale = Vector3.Scale(tree.transform.lossyScale, new Vector3(
                1f / terrain.transform.lossyScale.x, 1f / terrain.transform.lossyScale.y, 1f / terrain.transform.lossyScale.z))
                * Mathf.Lerp(minScale, maxScale, (float)random.NextDouble());
            PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
            Undo.RegisterCreatedObjectUndo(instance, "Посадить дерево");
            return;
        }
    }

    void EndStroke()
    {
        if (undoGroup < 0) return;
        Undo.CollapseUndoOperations(undoGroup);
        if (GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
        undoGroup = -1;
        hasPoint = false;
    }
}
