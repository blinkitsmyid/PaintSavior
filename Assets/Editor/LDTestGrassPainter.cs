using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class LDTestGrassPainter : EditorWindow
{
    private const string ScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string TerrainName = "Ground_Terrain";
    private const string GrassRoot = "Assets/Game/Environment/Grass";
    private const string ShaderPath = GrassRoot + "/StylizedGrass.shader";
    private static readonly string[] VariantNames = { "grass", "grass1", "grass2", "grass3" };
    private static readonly string[] MaterialPaths = VariantNames.Select(name => $"{GrassRoot}/Materials/{name}_Stylized.mat").ToArray();
    private static readonly string[] MeshPaths = VariantNames.Select(name => $"{GrassRoot}/Meshes/{name}_Mesh.asset").ToArray();
    private static readonly string[] PrefabPaths = VariantNames.Select(name => $"{GrassRoot}/Prefabs/{name}_Detail.prefab").ToArray();

    private int selectedVariant;
    private bool randomizeVariants = true;
    private bool paintEnabled;
    private float brushRadius = 3f;
    private int densityPerCell = 8;
    private float minHeight = 0.75f;
    private float maxHeight = 1.25f;
    private bool hasLastPoint;
    private Vector3 lastPoint;
    private string brushStatus = "Move the cursor over Ground_Terrain and drag to paint.";

    [MenuItem("Tools/Art/LD Test Grass Painter")]
    public static void OpenWindow()
    {
        var window = GetWindow<LDTestGrassPainter>("Grass Painter");
        window.minSize = new Vector2(320f, 310f);
        window.Show();
    }

    [MenuItem("Tools/Art/Setup LD Test Grass and Painter")]
    public static void SetupAndOpen()
    {
        if (EnsureGrassAssetsAndPrototypes())
            OpenWindow();
    }

    [MenuItem("Tools/Art/Scale LD Test Grass ×1000")]
    public static void ScaleAllGrassMeshes1000()
    {
        const float scaleFactor = 1000f;
        var changed = 0;
        for (var i = 0; i < MeshPaths.Length; i++)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPaths[i]);
            if (mesh == null || mesh.name.EndsWith("_Scale1000x", StringComparison.Ordinal))
                continue;

            var oldBounds = mesh.bounds;
            Undo.RegisterCompleteObjectUndo(mesh, "Scale grass mesh ×1000");
            var vertices = mesh.vertices;
            for (var vertex = 0; vertex < vertices.Length; vertex++)
                vertices[vertex] *= scaleFactor;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mesh.name += "_Scale1000x";
            EditorUtility.SetDirty(mesh);
            Debug.Log($"Scaled {VariantNames[i]} grass mesh ×1000. Bounds: {oldBounds.size} → {mesh.bounds.size}.");
            changed++;
        }

        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        Debug.Log(changed == 0
            ? "Grass meshes were already scaled ×1000."
            : $"Scaled {changed} grass variants ×1000. Existing paint layers and their height ranges were preserved.");
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void OnGUI()
    {
        var terrain = FindGrassTerrain();
        EditorGUILayout.LabelField("LD_test Terrain Grass", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(terrain == null
            ? $"Open {ScenePath} to paint on {TerrainName}."
            : $"Target: {terrain.name}. Grass is painted as native Terrain mesh details.", MessageType.Info);

        if (GUILayout.Button("Prepare shader, grass variants and terrain layers"))
            EnsureGrassAssetsAndPrototypes();
        if (GUILayout.Button("Scale all grass variants ×1000"))
            ScaleAllGrassMeshes1000();

        EditorGUILayout.Space(6f);
        selectedVariant = EditorGUILayout.Popup("Grass variant", selectedVariant, VariantNames);
        randomizeVariants = EditorGUILayout.Toggle("Mix all four variants", randomizeVariants);
        brushRadius = EditorGUILayout.Slider("Brush radius (m)", brushRadius, 0.5f, 18f);
        densityPerCell = EditorGUILayout.IntSlider("Brush density", densityPerCell, 1, 16);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Plant height multiplier", EditorStyles.boldLabel);
        minHeight = EditorGUILayout.Slider("Minimum height", minHeight, 0.2f, 3f);
        maxHeight = EditorGUILayout.Slider("Maximum height", maxHeight, minHeight, 4f);
        if (GUILayout.Button("Apply height to selected variant"))
            ApplyHeightRange(terrain, selectedVariant, minHeight, maxHeight);

        EditorGUILayout.Space(6f);
        using (new EditorGUI.DisabledScope(terrain == null || !HasGrassPrototypes(terrain)))
        {
            var newPaintEnabled = EditorGUILayout.ToggleLeft("Paint in Scene view (hold Shift to erase)", paintEnabled);
            if (newPaintEnabled != paintEnabled)
            {
                paintEnabled = newPaintEnabled;
                hasLastPoint = false;
                SceneView.RepaintAll();
            }
        }

        EditorGUILayout.HelpBox("With painting enabled, drag over the central terrain in Scene view. Adjust brush density and height here; the terrain stores grass as mesh detail layers.", MessageType.None);
        EditorGUILayout.LabelField(brushStatus, EditorStyles.miniLabel);
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!paintEnabled) return;
        var evt = Event.current;
        if (evt.alt) return;
        var controlId = GUIUtility.GetControlID("LDTestGrassPainterBrush".GetHashCode(), FocusType.Passive);

        // Scene tools compete for the default mouse control. Claim it during Layout
        // before other Terrain paint tools can consume the click.
        if (evt.type == EventType.Layout)
        {
            HandleUtility.AddDefaultControl(controlId);
            return;
        }

        var isMouseAction = evt.type == EventType.MouseDown || evt.type == EventType.MouseDrag || evt.type == EventType.MouseUp;
        if (isMouseAction && evt.button != 0) return;

        if (evt.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
        {
            GUIUtility.hotControl = 0;
            hasLastPoint = false;
            evt.Use();
            return;
        }

        var ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
        if (sceneView.camera == null || !TryRaycastGrassTerrain(ray, sceneView.camera.farClipPlane, out var terrain, out var hit))
        {
            return;
        }

        Handles.color = new Color(0.55f, 0.88f, 0.28f, 0.95f);
        Handles.DrawWireDisc(hit.point + hit.normal * 0.03f, hit.normal, brushRadius);
        if (evt.type == EventType.Repaint || !isMouseAction) return;

        if (evt.type == EventType.MouseDown)
        {
            GUIUtility.hotControl = controlId;
            hasLastPoint = false;
            PaintAt(terrain, hit.point, evt.shift);
            lastPoint = hit.point;
            hasLastPoint = true;
            evt.Use();
        }
        else if (evt.type == EventType.MouseDrag && GUIUtility.hotControl == controlId)
        {
            if (!hasLastPoint || Vector3.Distance(lastPoint, hit.point) >= brushRadius * 0.3f)
            {
                PaintAt(terrain, hit.point, evt.shift);
                lastPoint = hit.point;
                hasLastPoint = true;
            }
            evt.Use();
        }
    }

    private void PaintAt(Terrain terrain, Vector3 center, bool erase)
    {
        var data = terrain.terrainData;
        var prototypeIndices = FindPrototypeIndices(data);
        if (prototypeIndices.All(index => index < 0))
        {
            brushStatus = "No grass layers found. Press Prepare shader, grass variants and terrain layers.";
            Repaint();
            return;
        }

        var position = terrain.transform.position;
        var size = data.size;
        var resolutionX = data.detailWidth;
        var resolutionZ = data.detailHeight;
        var centerX = Mathf.RoundToInt((center.x - position.x) / size.x * (resolutionX - 1));
        var centerZ = Mathf.RoundToInt((center.z - position.z) / size.z * (resolutionZ - 1));
        var radiusX = Mathf.Max(1, Mathf.CeilToInt(brushRadius / size.x * resolutionX));
        var radiusZ = Mathf.Max(1, Mathf.CeilToInt(brushRadius / size.z * resolutionZ));
        var x0 = Mathf.Clamp(centerX - radiusX, 0, resolutionX - 1);
        var x1 = Mathf.Clamp(centerX + radiusX, 0, resolutionX - 1);
        var z0 = Mathf.Clamp(centerZ - radiusZ, 0, resolutionZ - 1);
        var z1 = Mathf.Clamp(centerZ + radiusZ, 0, resolutionZ - 1);
        var width = x1 - x0 + 1;
        var height = z1 - z0 + 1;

        var active = new List<int>();
        if (erase)
            active.AddRange(prototypeIndices.Where(index => index >= 0).Distinct());
        else if (randomizeVariants)
            active.AddRange(prototypeIndices.Where(index => index >= 0).Distinct());
        else if (prototypeIndices[selectedVariant] >= 0)
            active.Add(prototypeIndices[selectedVariant]);
        if (active.Count == 0) return;

        Undo.RegisterCompleteObjectUndo(data, erase ? "Erase terrain grass" : "Paint terrain grass");
        var layers = new Dictionary<int, int[,]>();
        foreach (var index in active)
            layers[index] = data.GetDetailLayer(x0, z0, width, height, index);

        for (var z = 0; z < height; z++)
        {
            var worldZ = position.z + (z0 + z) / (float)(resolutionZ - 1) * size.z;
            var dz = worldZ - center.z;
            for (var x = 0; x < width; x++)
            {
                var worldX = position.x + (x0 + x) / (float)(resolutionX - 1) * size.x;
                var distance = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(center.x, center.z));
                if (distance > brushRadius) continue;
                var falloff = 1f - distance / brushRadius;
                var amount = Mathf.Clamp(Mathf.RoundToInt(densityPerCell * Mathf.Lerp(0.25f, 1f, falloff)), 1, 16);

                if (erase)
                {
                    foreach (var index in active)
                        layers[index][z, x] = Mathf.Max(0, layers[index][z, x] - amount);
                }
                else
                {
                    var variantSlot = randomizeVariants ? UnityEngine.Random.Range(0, 4) : selectedVariant;
                    var index = prototypeIndices[variantSlot];
                    if (index >= 0 && layers.TryGetValue(index, out var layer))
                        layer[z, x] = Mathf.Max(layer[z, x], amount);
                }
            }
        }

        foreach (var entry in layers)
            data.SetDetailLayer(x0, z0, entry.Key, entry.Value);
        var totalInstances = layers.Values.Sum(layer => layer.Cast<int>().Sum());
        brushStatus = erase ? "Grass erased from the brush area." : $"Grass painted. Detail instances in brush area: {totalInstances}.";
        EditorUtility.SetDirty(data);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        terrain.Flush();
        Repaint();
        SceneView.RepaintAll();
    }

    private static bool EnsureGrassAssetsAndPrototypes()
    {
        var scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ScenePath} before preparing terrain grass. Current scene: {scene.path}");
            return false;
        }

        var terrains = FindGrassTerrains();
        if (terrains.Length == 0)
        {
            Debug.LogError($"Could not find any Terrain in {ScenePath}.");
            return false;
        }

        EnsureFolder("Assets/Game/Environment");
        EnsureFolder(GrassRoot);
        EnsureFolder(GrassRoot + "/Materials");
        EnsureFolder(GrassRoot + "/Meshes");
        EnsureFolder(GrassRoot + "/Prefabs");

        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath) ?? Shader.Find("Colourfur/Stylized Grass");
        if (shader == null)
        {
            Debug.LogError($"Grass shader is not imported yet: {ShaderPath}. Refresh Assets, then run Setup LD Test Grass and Painter again.");
            return false;
        }

        var prefabs = new GameObject[VariantNames.Length];
        for (var i = 0; i < VariantNames.Length; i++)
        {
            var texturePath = $"Assets/Art/Environment Props/Models/Props/{VariantNames[i]}/{VariantNames[i]}_Texture_01.png";
            var modelPath = $"Assets/Art/Environment Props/Models/{VariantNames[i]}.fbx";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (texture == null || model == null)
            {
                Debug.LogError($"Grass source is missing. Expected {modelPath} and {texturePath}.");
                return false;
            }

            var textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (textureImporter != null && !textureImporter.alphaIsTransparency)
            {
                textureImporter.alphaIsTransparency = true;
                textureImporter.mipmapEnabled = true;
                textureImporter.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }

            var material = EnsureGrassMaterial(shader, texture, i);
            var mesh = EnsureGrassMesh(model, MeshPaths[i], VariantNames[i]);
            prefabs[i] = EnsureGrassPrefab(mesh, material, PrefabPaths[i], VariantNames[i]);
            if (prefabs[i] == null) return false;
        }

        foreach (var terrain in terrains)
        {
            var data = terrain.terrainData;
            if (data == null) continue;
            if (data.detailResolution < 128)
                data.SetDetailResolution(512, 16);

            var prototypes = data.detailPrototypes.ToList();
            var indices = new int[VariantNames.Length];
            for (var i = 0; i < prefabs.Length; i++)
            {
                var index = prototypes.FindIndex(prototype => prototype.prototype == prefabs[i]);
                if (index < 0)
                {
                    index = prototypes.Count;
                    prototypes.Add(CreatePrototype(prefabs[i], i, 0.75f, 1.25f));
                }
                else
                {
                    var prototype = prototypes[index];
                    prototype.usePrototypeMesh = true;
                    prototype.useInstancing = true;
                    prototype.renderMode = DetailRenderMode.VertexLit;
                    prototypes[index] = prototype;
                }
                indices[i] = index;
            }

            data.detailPrototypes = prototypes.ToArray();
            EditorUtility.SetDirty(data);
            terrain.detailObjectDensity = 0.9f;
            terrain.detailObjectDistance = Mathf.Max(terrain.detailObjectDistance, 100f);
            EditorUtility.SetDirty(terrain);
            Debug.Log($"Prepared grass prototypes on {terrain.name}. Detail resolution: {data.detailResolution}; prototype indices: {string.Join(", ", indices)}.");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Prepared the stylized grass shader and four mesh detail layers on {terrains.Length} terrain tile(s).");
        return true;
    }

    private static Material EnsureGrassMaterial(Shader shader, Texture2D texture, int index)
    {
        var path = MaterialPaths[index];
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = VariantNames[index] + "_Stylized" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_Tint", new Color(0.94f, 1f, 0.82f, 1f));
        material.SetFloat("_Cutoff", 0.38f);
        material.SetFloat("_WindAmplitude", 0.075f);
        material.SetFloat("_WindSpeed", 0.7f);
        material.SetFloat("_BendHeight", 1.4f);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh EnsureGrassMesh(GameObject model, string path, string name)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var filters = model.GetComponentsInChildren<MeshFilter>(true);
        var combines = new List<CombineInstance>();
        foreach (var filter in filters)
        {
            var sourceMesh = filter.sharedMesh;
            if (sourceMesh == null) continue;
            for (var subMesh = 0; subMesh < sourceMesh.subMeshCount; subMesh++)
            {
                combines.Add(new CombineInstance
                {
                    mesh = sourceMesh,
                    subMeshIndex = subMesh,
                    transform = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix
                });
            }
        }
        if (combines.Count == 0)
        {
            Debug.LogError($"No mesh was found in the grass model {model.name}.");
            return null;
        }

        var mesh = new Mesh { name = name + "_GrassMesh" };
        if (combines.Sum(item => item.mesh.vertexCount) > 65535)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.CombineMeshes(combines.ToArray(), true, true, false);
        var offset = new Vector3(-mesh.bounds.center.x, -mesh.bounds.min.y, -mesh.bounds.center.z);
        var vertices = mesh.vertices;
        for (var i = 0; i < vertices.Length; i++) vertices[i] += offset;
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject EnsureGrassPrefab(Mesh mesh, Material material, string path, string name)
    {
        if (mesh == null) return null;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var root = new GameObject(name + "_Detail");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = material;
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static DetailPrototype CreatePrototype(GameObject prefab, int index, float min, float max)
    {
        return new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            useInstancing = true,
            renderMode = DetailRenderMode.VertexLit,
            minWidth = 0.75f,
            maxWidth = 1.25f,
            minHeight = min,
            maxHeight = max,
            noiseSpread = 0.18f,
            healthyColor = new Color(0.83f, 0.96f, 0.68f, 1f),
            dryColor = new Color(0.76f, 0.74f, 0.46f, 1f),
            holeEdgePadding = 0.1f,
            noiseSeed = (byte)(35 + index * 29)
        };
    }

    private static void ApplyHeightRange(Terrain terrain, int variant, float min, float max)
    {
        if (terrain == null || terrain.terrainData == null) return;
        var data = terrain.terrainData;
        var prototypes = data.detailPrototypes;
        var index = FindPrototypeIndices(data)[variant];
        if (index < 0 || index >= prototypes.Length)
        {
            Debug.LogWarning("Prepare the grass detail layers before changing plant height.");
            return;
        }

        Undo.RegisterCompleteObjectUndo(data, "Adjust grass height range");
        prototypes[index].minHeight = min;
        prototypes[index].maxHeight = Mathf.Max(min, max);
        prototypes[index].minWidth = min * 0.9f;
        prototypes[index].maxWidth = max * 0.9f;
        data.detailPrototypes = prototypes;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        EditorSceneManager.SaveScene(terrain.gameObject.scene);
        Debug.Log($"Applied {min:F2}–{max:F2} height variation to the {VariantNames[variant]} terrain grass layer.");
    }

    private static int[] FindPrototypeIndices(TerrainData data)
    {
        var indices = Enumerable.Repeat(-1, VariantNames.Length).ToArray();
        var prototypes = data.detailPrototypes;
        for (var i = 0; i < prototypes.Length; i++)
        {
            for (var variant = 0; variant < PrefabPaths.Length; variant++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPaths[variant]);
                if (prefab != null && prototypes[i].prototype == prefab)
                    indices[variant] = i;
            }
        }
        return indices;
    }

    private static bool HasGrassPrototypes(Terrain terrain)
    {
        return terrain != null && FindPrototypeIndices(terrain.terrainData).Any(index => index >= 0);
    }

    private static Terrain FindGrassTerrain()
    {
        if (SceneManager.GetActiveScene().path != ScenePath) return null;
        var terrains = FindGrassTerrains();
        return terrains.FirstOrDefault(terrain => terrain.name == TerrainName) ?? terrains.FirstOrDefault();
    }

    private static Terrain[] FindGrassTerrains()
    {
        if (SceneManager.GetActiveScene().path != ScenePath) return Array.Empty<Terrain>();
        return UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)
            .Where(terrain => terrain != null && terrain.terrainData != null)
            .OrderBy(terrain => terrain.name == TerrainName ? 0 : 1)
            .ThenBy(terrain => terrain.transform.position.x)
            .ThenBy(terrain => terrain.transform.position.z)
            .ToArray();
    }

    private static bool TryRaycastGrassTerrain(Ray ray, float maxDistance, out Terrain terrain, out RaycastHit hit)
    {
        terrain = null;
        hit = default;
        var nearestDistance = maxDistance;
        foreach (var candidate in FindGrassTerrains())
        {
            var collider = candidate.GetComponent<TerrainCollider>();
            if (collider != null && collider.Raycast(ray, out var candidateHit, nearestDistance))
            {
                nearestDistance = candidateHit.distance;
                terrain = candidate;
                hit = candidateHit;
            }
        }
        return terrain != null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        var folder = System.IO.Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent))
            AssetDatabase.CreateFolder(parent, folder);
    }
}

[InitializeOnLoad]
internal static class LDTestGrassScaleOnLoad
{
    static LDTestGrassScaleOnLoad()
    {
        EditorApplication.delayCall += ScaleGrassOnce;
    }

    private static void ScaleGrassOnce()
    {
        var meshPaths = new[]
        {
            "Assets/Game/Environment/Grass/Meshes/grass_Mesh.asset",
            "Assets/Game/Environment/Grass/Meshes/grass1_Mesh.asset",
            "Assets/Game/Environment/Grass/Meshes/grass2_Mesh.asset",
            "Assets/Game/Environment/Grass/Meshes/grass3_Mesh.asset"
        };
        var needsScaling = meshPaths.Any(path =>
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            return mesh != null && !mesh.name.EndsWith("_Scale1000x", StringComparison.Ordinal);
        });
        if (needsScaling)
            LDTestGrassPainter.ScaleAllGrassMeshes1000();
    }
}
