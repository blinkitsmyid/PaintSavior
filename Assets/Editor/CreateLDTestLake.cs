using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CreateLDTestLake
{
    private const string ScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string LakeObjectName = "LDTest_CartoonLake";
    private const string MeshPath = "Assets/Game/Environment/Water/LDTest_LakeSurface.asset";
    private const string MaterialPath = "Assets/Game/Environment/Water/LDTest_CartoonWater.mat";
    private const string AutoApplyKey = "Colourfur.LDTest.CartoonLake.AutoApplied";
    private const int RadialSegments = 512;
    private const int RadialRings = 96;
    private const float LakeRadiusX = 18f;
    private const float LakeRadiusZ = 13f;
    private const float BasinRadiusX = 26f;
    private const float BasinRadiusZ = 20f;
    private const float BasinDepth = 2.4f;

    static CreateLDTestLake()
    {
        EditorApplication.delayCall += AutoCreateInOpenScene;
    }

    [MenuItem("Tools/Art/Create LD Test Cartoon Lake")]
    public static void CreateOrUpdateFromMenu()
    {
        CreateOrUpdate();
    }

    [MenuItem("Tools/Art/Refine LD Test Lake Surface")]
    public static void RefineExistingLakeSurface()
    {
        var scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ScenePath} before refining the lake surface. Current scene: {scene.path}");
            return;
        }

        var lake = GameObject.Find(LakeObjectName);
        if (lake == null)
        {
            Debug.LogError($"Could not find {LakeObjectName} in {ScenePath}.");
            return;
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            Debug.LogError($"Lake mesh was not found at {MeshPath}.");
            return;
        }

        Undo.RegisterCompleteObjectUndo(mesh, "Refine cartoon lake surface");
        BuildLakeMesh(mesh);
        EditorUtility.SetDirty(mesh);
        EditorUtility.SetDirty(lake);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Refined {LakeObjectName} to {RadialRings} radial rings × {RadialSegments} shoreline segments. Its position, size, and water material were preserved.");
    }

    private static void AutoCreateInOpenScene()
    {
        if (EditorPrefs.GetBool(AutoApplyKey, false)) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (CreateOrUpdate())
            EditorPrefs.SetBool(AutoApplyKey, true);
    }

    private static bool CreateOrUpdate()
    {
        var scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ScenePath} before creating the lake. Current scene: {scene.path}");
            return false;
        }

        var terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        var ground = Array.Find(terrains, terrain => terrain.name == "Ground_Terrain");
        var target = Array.Find(terrains, terrain => terrain.name == "Terrain_(60.00, -9.50, -184.00)");
        if (ground == null || target == null || ground.terrainData == null || target.terrainData == null)
        {
            Debug.LogError($"Could not find Ground_Terrain and Terrain_(60.00, -9.50, -184.00) in {ScenePath}.");
            return false;
        }

        var groundBounds = GetBounds(ground);
        var targetBounds = GetBounds(target);
        FindClosestPoint(groundBounds.min.x, groundBounds.max.x, targetBounds.min.x, targetBounds.max.x,
            out var groundX, out var targetX);
        FindClosestPoint(groundBounds.min.z, groundBounds.max.z, targetBounds.min.z, targetBounds.max.z,
            out var groundZ, out var targetZ);

        var center = new Vector3((groundX + targetX) * 0.5f, 0f, (groundZ + targetZ) * 0.5f);
        var groundHeight = WorldHeightAt(ground, new Vector2(groundX, groundZ));
        var targetHeight = WorldHeightAt(target, new Vector2(targetX, targetZ));
        var waterLevel = Mathf.Min(groundHeight, targetHeight) + 0.08f;

        var shader = Shader.Find("Colourfur/Stylized Lake Water");
        if (shader == null)
        {
            Debug.LogError("The stylized lake shader has not imported yet. Refresh Assets and run Tools > Art > Create LD Test Cartoon Lake.");
            return false;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "LDTest_CartoonWater" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.shader = shader;
        material.SetColor("_DeepColor", new Color(0.035f, 0.22f, 0.38f, 1f));
        material.SetColor("_ShallowColor", new Color(0.16f, 0.62f, 0.74f, 1f));
        material.SetColor("_FoamColor", new Color(0.90f, 0.97f, 0.95f, 1f));
        material.SetFloat("_Opacity", 0.94f);
        material.SetFloat("_WaveAmplitude", 0.055f);
        material.SetFloat("_WaveFrequency", 0.24f);
        material.SetFloat("_WaveSpeed", 0.35f);
        material.SetFloat("_FoamWidth", 0.085f);
        material.renderQueue = 3000;
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "LDTest_LakeSurface" };
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }
        BuildLakeMesh(mesh);
        EditorUtility.SetDirty(mesh);

        var lake = GameObject.Find(LakeObjectName);
        var isNewLake = lake == null;
        if (lake == null)
        {
            lake = new GameObject(LakeObjectName, typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(lake, "Create cartoon lake");
            SceneManager.MoveGameObjectToScene(lake, scene);
        }

        if (isNewLake)
        {
            lake.transform.SetPositionAndRotation(new Vector3(center.x, waterLevel, center.z), Quaternion.identity);
            lake.transform.localScale = Vector3.one;
        }
        var filter = lake.GetComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = lake.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        lake.isStatic = false;

        ShapeShallowBasin(terrains, center, waterLevel);

        EditorUtility.SetDirty(lake);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.Frame(new Bounds(new Vector3(center.x, waterLevel - 1f, center.z), new Vector3(55f, 15f, 45f)), true);

        Debug.Log($"Created a gently animated cartoon lake at the closest Ground_Terrain / {target.name} junction ({center.x:F1}, {waterLevel:F1}, {center.z:F1}). Water shader and material are reusable assets in {System.IO.Path.GetDirectoryName(MaterialPath)}.");
        return true;
    }

    private static Bounds GetBounds(Terrain terrain)
    {
        var position = terrain.transform.position;
        var size = terrain.terrainData.size;
        return new Bounds(position + new Vector3(size.x, size.y, size.z) * 0.5f, size);
    }

    private static void FindClosestPoint(float aMin, float aMax, float bMin, float bMax, out float aPoint, out float bPoint)
    {
        if (aMax <= bMin)
        {
            aPoint = aMax;
            bPoint = bMin;
        }
        else if (bMax <= aMin)
        {
            aPoint = aMin;
            bPoint = bMax;
        }
        else
        {
            var overlapCenter = (Mathf.Max(aMin, bMin) + Mathf.Min(aMax, bMax)) * 0.5f;
            aPoint = overlapCenter;
            bPoint = overlapCenter;
        }
    }

    private static float WorldHeightAt(Terrain terrain, Vector2 worldXZ)
    {
        var position = terrain.transform.position;
        var size = terrain.terrainData.size;
        var u = Mathf.Clamp01((worldXZ.x - position.x) / size.x);
        var v = Mathf.Clamp01((worldXZ.y - position.z) / size.z);
        return position.y + terrain.terrainData.GetInterpolatedHeight(u, v);
    }

    private static void ShapeShallowBasin(IEnumerable<Terrain> terrains, Vector3 center, float waterLevel)
    {
        foreach (var terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            var position = terrain.transform.position;
            var size = terrain.terrainData.size;
            if (position.x > center.x + BasinRadiusX || position.x + size.x < center.x - BasinRadiusX ||
                position.z > center.z + BasinRadiusZ || position.z + size.z < center.z - BasinRadiusZ)
                continue;

            var data = terrain.terrainData;
            var resolution = data.heightmapResolution;
            var scaleX = (resolution - 1f) / size.x;
            var scaleZ = (resolution - 1f) / size.z;
            var x0 = Mathf.Clamp(Mathf.FloorToInt((center.x - BasinRadiusX - position.x) * scaleX), 0, resolution - 1);
            var x1 = Mathf.Clamp(Mathf.CeilToInt((center.x + BasinRadiusX - position.x) * scaleX), 0, resolution - 1);
            var z0 = Mathf.Clamp(Mathf.FloorToInt((center.z - BasinRadiusZ - position.z) * scaleZ), 0, resolution - 1);
            var z1 = Mathf.Clamp(Mathf.CeilToInt((center.z + BasinRadiusZ - position.z) * scaleZ), 0, resolution - 1);
            var heights = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            var changed = false;

            Undo.RegisterCompleteObjectUndo(data, "Carve shallow LD_test lake basin");
            for (var z = 0; z < heights.GetLength(0); z++)
            {
                var worldZ = position.z + (z0 + z) / scaleZ;
                var dz = (worldZ - center.z) / BasinRadiusZ;
                for (var x = 0; x < heights.GetLength(1); x++)
                {
                    var worldX = position.x + (x0 + x) / scaleX;
                    var dx = (worldX - center.x) / BasinRadiusX;
                    var radius = Mathf.Sqrt(dx * dx + dz * dz);
                    if (radius >= 1f) continue;

                    var shore = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, radius));
                    var targetHeight = Mathf.Lerp(waterLevel - BasinDepth, waterLevel + 0.35f, shore);
                    heights[z, x] = Mathf.Clamp01((targetHeight - position.y) / size.y);
                    changed = true;
                }
            }

            if (!changed) continue;
            data.SetHeights(x0, z0, heights);
            EditorUtility.SetDirty(data);
            terrain.Flush();
        }
    }

    private static void BuildLakeMesh(Mesh mesh)
    {
        mesh.Clear();
        var vertices = new Vector3[(RadialRings + 1) * RadialSegments];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[RadialRings * RadialSegments * 6];

        for (var ring = 0; ring <= RadialRings; ring++)
        {
            var radius = ring / (float)RadialRings;
            for (var segment = 0; segment < RadialSegments; segment++)
            {
                var angle01 = segment / (float)RadialSegments;
                var angle = angle01 * Mathf.PI * 2f;
                var shoreline = 1f + 0.055f * Mathf.Sin(angle * 3f + 0.4f)
                                   + 0.032f * Mathf.Sin(angle * 5f - 1.1f)
                                   + 0.018f * Mathf.Cos(angle * 9f + 0.8f);
                var index = ring * RadialSegments + segment;
                vertices[index] = new Vector3(Mathf.Cos(angle) * LakeRadiusX * radius * shoreline, 0f,
                    Mathf.Sin(angle) * LakeRadiusZ * radius * shoreline);
                uv[index] = new Vector2(radius, angle01);
            }
        }

        var triangleIndex = 0;
        for (var ring = 0; ring < RadialRings; ring++)
        {
            for (var segment = 0; segment < RadialSegments; segment++)
            {
                var next = (segment + 1) % RadialSegments;
                var currentInner = ring * RadialSegments + segment;
                var nextInner = ring * RadialSegments + next;
                var currentOuter = (ring + 1) * RadialSegments + segment;
                var nextOuter = (ring + 1) * RadialSegments + next;
                triangles[triangleIndex++] = currentInner;
                triangles[triangleIndex++] = nextOuter;
                triangles[triangleIndex++] = currentOuter;
                triangles[triangleIndex++] = currentInner;
                triangles[triangleIndex++] = nextInner;
                triangles[triangleIndex++] = nextOuter;
            }
        }

        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
