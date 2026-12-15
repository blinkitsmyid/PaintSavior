using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class TerrainPuddleBrush : EditorWindow
{
    const string LakeMaterial = "Assets/Game/Environment/Water/LDTest_CartoonWater.mat";
    [SerializeField] float radius = 1.5f;
    Material water;
    bool painting, disconnected;
    int control;
    Scene scene;
    readonly List<Vector3> stamps = new List<Vector3>();

    [MenuItem("Tools/Art/Terrain Puddle Brush")]
    static void Open() => GetWindow<TerrainPuddleBrush>("Кисть луж");

    void OnEnable()
    {
        water = AssetDatabase.LoadAssetAtPath<Material>(LakeMaterial);
        SceneView.duringSceneGui += Draw;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= Draw;
        Cancel();
        SceneView.RepaintAll();
    }

    void OnGUI()
    {
        radius = EditorGUILayout.Slider("Радиус кисти, м", radius, 0.25f, 8f);
        if (!water) EditorGUILayout.HelpBox("Не найден материал озера LDTest_CartoonWater.", MessageType.Error);
        using (new EditorGUI.DisabledScope(!water || EditorApplication.isPlayingOrWillChangePlaymode))
            painting = GUILayout.Toggle(painting, "Рисовать лужи", "Button");
        EditorGUILayout.HelpBox("Щёлкните по террейну или ведите с зажатой ЛКМ. Отпустите кнопку, чтобы создать лужу. Esc отменяет рисование, Ctrl+Z отменяет готовый мазок.", MessageType.None);
    }

    static bool CanPaint(Terrain t) => t && t.terrainData && t.isActiveAndEnabled &&
        !SceneVisibilityManager.instance.IsHidden(t.gameObject) &&
        !SceneVisibilityManager.instance.IsPickingDisabled(t.gameObject);

    void Cancel()
    {
        if (control != 0 && GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
        control = 0;
        stamps.Clear();
        disconnected = true;
    }

    void Draw(SceneView view)
    {
        var e = Event.current;
        if (!painting || !water || EditorApplication.isPlayingOrWillChangePlaymode ||
            !StageUtility.GetCurrentStageHandle().Equals(StageUtility.GetMainStageHandle()))
        {
            if (control != 0) Cancel();
            return;
        }
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (control != 0)
        {
            if (e.rawType == EventType.MouseUp && e.button == 0)
            {
                try { Commit(); }
                finally { Cancel(); }
                e.Use();
                view.Repaint();
                return;
            }
            if ((e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) ||
                e.type == EventType.Ignore || GUIUtility.hotControl != control)
            {
                Cancel();
                view.Repaint();
                return;
            }
        }
        if (e.alt) { disconnected = true; return; }
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        float nearest = float.PositiveInfinity;
        Terrain target = null;
        RaycastHit hit = default;
        foreach (var terrain in Terrain.activeTerrains)
        {
            if (!CanPaint(terrain) || (control != 0 && terrain.gameObject.scene != scene)) continue;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider && collider.enabled && collider.Raycast(ray, out var candidate, nearest))
            {
                target = terrain;
                nearest = candidate.distance;
                hit = candidate;
            }
        }
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
        if (e.type == EventType.Repaint)
        {
            using (new Handles.DrawingScope(new Color(0.25f, 0.85f, 0.95f, 0.25f)))
                foreach (var p in stamps) Handles.DrawSolidDisc(p, Vector3.up, radius);
            if (target)
                using (new Handles.DrawingScope(Color.cyan)) Handles.DrawWireDisc(hit.point, hit.normal, radius);
        }
        if (!target) { disconnected = true; return; }
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
        if (e.type == EventType.MouseDown && e.button == 0 && HandleUtility.nearestControl == id && GUIUtility.hotControl == 0)
        {
            scene = target.gameObject.scene;
            GUIUtility.hotControl = control = id;
            stamps.Add(hit.point);
            disconnected = false;
            e.Use();
        }
        else if (control != 0 && e.type == EventType.MouseDrag && e.button == 0)
        {
            Vector3 last = stamps[stamps.Count - 1];
            Vector2 delta = new Vector2(hit.point.x-last.x, hit.point.z-last.z);
            float length = delta.magnitude, step = radius * 0.3f;
            if (disconnected) stamps.Add(hit.point);
            else
                for (float d = step; d <= length; d += step)
                    stamps.Add(Vector3.Lerp(last, hit.point, d / length));
            disconnected = false;
            e.Use();
        }
    }

    void Commit()
    {
        if (!scene.IsValid() || !scene.isLoaded || stamps.Count == 0) return;
        var surface = new Surface(stamps[0], radius);
        foreach (var terrain in Terrain.activeTerrains)
            if (CanPaint(terrain) && terrain.gameObject.scene == scene)
                surface.AddTile(terrain, stamps);
        Mesh mesh = surface.Finish();
        if (!mesh) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        const string action = "Нарисовать лужу";
        Undo.SetCurrentGroupName(action);
        var go = new GameObject("Лужа", typeof(MeshFilter), typeof(MeshRenderer));
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = stamps[0];
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = water;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        Undo.RegisterCreatedObjectUndo(mesh, action);
        Undo.RegisterCreatedObjectUndo(go, action);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // Distance to the nearest brush centre defines a single shoreline for the whole stroke.
    sealed class Surface
    {
        readonly Vector3 origin;
        readonly float radius;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        readonly Dictionary<Vector2, int> indices = new Dictionary<Vector2, int>();
        public Surface(Vector3 origin, float radius) { this.origin = origin; this.radius = radius; }

        public void AddTile(Terrain terrain, List<Vector3> stamps)
        {
            var data = terrain.terrainData;
            var pos = terrain.GetPosition();
            var size = data.size;
            // Align to terrain cells so that holes and tile boundaries remain sharp.
            int cells = data.heightmapResolution - 1;
            int nx = cells * Mathf.Max(1, Mathf.CeilToInt(size.x / cells / (radius / 6)));
            int nz = cells * Mathf.Max(1, Mathf.CeilToInt(size.z / cells / (radius / 6)));
            var step = new Vector2(size.x / nx, size.z / nz);
            var distances = new Dictionary<Vector2Int, float>();
            var active = new HashSet<Vector2Int>();
            foreach (var stamp in stamps)
            {
                float x = stamp.x - pos.x, z = stamp.z - pos.z;
                if (x < -radius || z < -radius || x > size.x + radius || z > size.z + radius) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((x-radius)/step.x)-1);
                int z0 = Mathf.Max(0, Mathf.FloorToInt((z-radius)/step.y)-1);
                int x1 = Mathf.Min(nx, Mathf.CeilToInt((x+radius)/step.x)+1);
                int z1 = Mathf.Min(nz, Mathf.CeilToInt((z+radius)/step.y)+1);
                for (int j=z0; j<=z1; j++)
                for (int i=x0; i<=x1; i++)
                {
                    var key = new Vector2Int(i,j);
                    float d = new Vector2(i*step.x-x, j*step.y-z).magnitude;
                    if (!distances.TryGetValue(key,out float old) || d<old) distances[key]=d;
                    if (i<x1 && j<z1) active.Add(key);
                }
            }
            indices.Clear();
            var polygon = new int[4];
            int Vertex(Vector2 grid, float d)
            {
                if (indices.TryGetValue(grid,out int index)) return index;
                float u=grid.x/nx, v=grid.y/nz;
                var world = pos + new Vector3(u*size.x, data.GetInterpolatedHeight(u,v)+0.035f, v*size.z);
                index=vertices.Count;
                indices.Add(grid,index);
                vertices.Add(world-origin);
                uv.Add(new Vector2(Mathf.Clamp01(d/radius), (world.x+world.z)*0.05f));
                return index;
            }
            void ClipTriangle(Vector2Int a, Vector2Int b, Vector2Int c)
            {
                int count=0;
                void Edge(Vector2Int from,Vector2Int to)
                {
                    float df=distances[from], dt=distances[to];
                    if (df<radius) polygon[count++]=Vertex(from,df);
                    if ((df<radius)==(dt<radius)) return;
                    // Use a consistent edge order in both adjacent triangles.
                    if (df>dt) { (from,to)=(to,from); (df,dt)=(dt,df); }
                    polygon[count++]=Vertex(Vector2.Lerp(from,to,(radius-df)/(dt-df)),radius);
                }
                Edge(a,b); Edge(b,c); Edge(c,a);
                for(int k=2;k<count;k++)
                {
                    triangles.Add(polygon[0]); triangles.Add(polygon[k-1]); triangles.Add(polygon[k]);
                }
            }
            foreach(var a in active)
            {
                if (data.IsHole((int)((a.x+0.5f)/nx*data.holesResolution),
                                (int)((a.y+0.5f)/nz*data.holesResolution))) continue;
                var b=a+Vector2Int.up; var c=a+Vector2Int.one; var d=a+Vector2Int.right;
                ClipTriangle(a,b,c); ClipTriangle(a,c,d);
            }
        }

        public Mesh Finish()
        {
            if (triangles.Count==0) return null;
            var mesh=new Mesh { name="Поверхность лужи", indexFormat=vertices.Count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
            return mesh;
        }
    }
}
