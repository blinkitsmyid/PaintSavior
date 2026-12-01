using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(TerrainGrassScatter))]
public sealed class TerrainGrassScatterEditor : Editor
{
    private const string OutputFolder = "Assets/Game/Environment/Grass/Generated";
    private const string OutputRootName = "Generated Volumetric Grass";
    private const int MaxInstances = 50000;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawDefaultInspector();
        serializedObject.ApplyModifiedProperties();
        var scatter = (TerrainGrassScatter)target;
        EditorGUILayout.Space(8);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Generate / Update")) Generate(scatter);
            if (GUILayout.Button("Clear")) Clear(scatter);
        }
        EditorGUILayout.HelpBox(scatter.generated
            ? "Generated. Change settings and regenerate to apply them."
            : "Assign matching mesh and material arrays, then generate grass on this Terrain.", MessageType.Info);
    }

    [MenuItem("Tools/Art/Add Grass Scatter To Selected Terrains")]
    private static void AddToSelectedTerrains()
    {
        var terrains = Selection.gameObjects
            .SelectMany(go => go.GetComponentsInChildren<Terrain>(true))
            .Where(t => t != null && t.terrainData != null).Distinct().ToArray();
        if (terrains.Length == 0)
        {
            EditorUtility.DisplayDialog("Grass Scatter", "Select one or more Terrain objects first.", "OK");
            return;
        }
        var names = new[] { "grass", "grass1", "grass2", "grass3" };
        var meshes = names.Select(n => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Game/Environment/Grass/Meshes/{n}_Mesh.asset")).ToArray();
        var materials = names.Select(n => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Game/Environment/Grass/Materials/{n}_Stylized.mat")).ToArray();
        foreach (var terrain in terrains)
        {
            var scatter = terrain.GetComponent<TerrainGrassScatter>();
            if (scatter == null) scatter = Undo.AddComponent<TerrainGrassScatter>(terrain.gameObject);
            scatter.meshes = meshes;
            scatter.materials = materials;
            EditorUtility.SetDirty(scatter);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"Added grass scatter settings to {terrains.Length} Terrain tile(s).");
    }

    private static void Generate(TerrainGrassScatter scatter)
    {
        var terrain = scatter.GetComponent<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            EditorUtility.DisplayDialog("Grass Scatter", "Add this component to a GameObject with a Terrain component.", "OK");
            return;
        }
        var countVariants = Mathf.Min(scatter.meshes.Length, scatter.materials.Length);
        if (countVariants == 0 || scatter.meshes.Take(countVariants).Any(m => m == null) || scatter.materials.Take(countVariants).Any(m => m == null))
        {
            EditorUtility.DisplayDialog("Grass Scatter", "Assign a mesh and matching material for each variant.", "OK");
            return;
        }

        EnsureFolder(OutputFolder);
        Clear(scatter);
        var rootObject = new GameObject(OutputRootName);
        Undo.RegisterCreatedObjectUndo(rootObject, "Generate volumetric grass");
        scatter.generatedRoot = rootObject;
        var data = terrain.terrainData;
        var size = data.size;
        var requested = Mathf.Clamp(Mathf.RoundToInt(size.x * size.z * scatter.densityPerSquareMetre), 0, MaxInstances);
        var random = new System.Random(scatter.randomSeed);
        var points = GeneratePoints(random, requested, size.x, size.z, scatter.minDistance, scatter.spacingVariation);
        var batches = Enumerable.Range(0, countVariants).Select(_ => new List<CombineInstance>()).ToArray();
        var terrainPosition = terrain.transform.position;
        var placed = 0;

        try
        {
            foreach (var point in points)
            {
                var terrainSurface = terrain.transform.TransformPoint(new Vector3(point.x, 0f, point.y));
                var worldY = terrain.SampleHeight(terrainSurface) + terrainPosition.y;
                if (worldY < terrainPosition.y || worldY > terrainPosition.y + size.y) continue;
                var variant = random.Next(countVariants);
                var width = Mathf.Lerp(scatter.minWidth, scatter.maxWidth, (float)random.NextDouble());
                var height = Mathf.Lerp(scatter.minHeight, scatter.maxHeight, (float)random.NextDouble());
                var yaw = (float)random.NextDouble() * 360f;
                // FBX import settings and the generated mesh assets use Unity Y-up.
                // Do not infer the up axis from bounds: broad leaf clusters can be wider
                // than they are tall, which made the previous heuristic tip some variants.
                var rotation = Quaternion.Euler(0f, yaw, 0f);
                var matrix = Matrix4x4.TRS(new Vector3(terrainSurface.x, worldY, terrainSurface.z), rotation, new Vector3(width, height, width));
                batches[variant].Add(new CombineInstance { mesh = scatter.meshes[variant], transform = matrix });
                placed++;
            }

            var outputMeshes = new List<Mesh>();
            var outputMaterials = new List<Material>();
            for (var i = 0; i < countVariants; i++)
            {
                if (batches[i].Count == 0) continue;
                var combined = new Mesh
                {
                    name = $"{terrain.name}_{scatter.meshes[i].name}_Scatter",
                    indexFormat = batches[i].Sum(c => c.mesh.vertexCount) > 65535
                        ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };
                combined.CombineMeshes(batches[i].ToArray(), true, true, false);
                combined.RecalculateBounds();
                var path = $"{OutputFolder}/{Sanitize(terrain.name)}_{i}_Scatter.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(combined, path);
                outputMeshes.Add(combined);
                outputMaterials.Add(scatter.materials[i]);
                var child = new GameObject(scatter.meshes[i].name + " Instances");
                child.transform.SetParent(rootObject.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = combined;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = scatter.materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            scatter.generatedMeshes = outputMeshes.ToArray();
            scatter.generatedMaterials = outputMaterials.ToArray();
            scatter.generated = true;
            EditorUtility.SetDirty(scatter);
            EditorSceneManager.MarkSceneDirty(scatter.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Generated {placed:N0} volumetric grass plants across {countVariants} variants on {terrain.name}.");
        }
        catch
        {
            if (rootObject != null) Undo.DestroyObjectImmediate(rootObject);
            scatter.generatedRoot = null;
            throw;
        }
    }

    private static List<Vector2> GeneratePoints(System.Random random, int count, float width, float length, float minDistance, float variation)
    {
        var points = new List<Vector2>(count);
        if (count == 0) return points;
        var cell = Mathf.Max(0.05f, minDistance / Mathf.Sqrt(2f));
        var gridWidth = Mathf.Max(1, Mathf.CeilToInt(width / cell));
        var gridHeight = Mathf.Max(1, Mathf.CeilToInt(length / cell));
        var grid = new List<int>[gridWidth * gridHeight];
        for (var attempt = 0; attempt < count * 35 && points.Count < count; attempt++)
        {
            var point = new Vector2((float)random.NextDouble() * width, (float)random.NextDouble() * length);
            var gx = Mathf.Clamp((int)(point.x / cell), 0, gridWidth - 1);
            var gy = Mathf.Clamp((int)(point.y / cell), 0, gridHeight - 1);
            var valid = true;
            for (var y = Mathf.Max(0, gy - 2); y <= Mathf.Min(gridHeight - 1, gy + 2) && valid; y++)
            for (var x = Mathf.Max(0, gx - 2); x <= Mathf.Min(gridWidth - 1, gx + 2) && valid; x++)
            {
                var bucket = grid[y * gridWidth + x];
                if (bucket == null) continue;
                foreach (var index in bucket)
                {
                    var other = points[index];
                    var required = minDistance + (float)random.NextDouble() * variation;
                    if ((other - point).sqrMagnitude < required * required) { valid = false; break; }
                }
            }
            if (!valid) continue;
            var id = points.Count;
            points.Add(point);
            var slot = gy * gridWidth + gx;
            if (grid[slot] == null) grid[slot] = new List<int>();
            grid[slot].Add(id);
        }
        return points;
    }

    private static void Clear(TerrainGrassScatter scatter)
    {
        var generatedRoot = scatter.generatedRoot;
        if (generatedRoot == null)
        {
            var child = scatter.transform.Find(OutputRootName);
            if (child != null) generatedRoot = child.gameObject;
        }
        if (generatedRoot != null) Undo.DestroyObjectImmediate(generatedRoot);
        scatter.generatedRoot = null;
        scatter.generatedMeshes = Array.Empty<Mesh>();
        scatter.generatedMaterials = Array.Empty<Material>();
        scatter.generated = false;
        EditorUtility.SetDirty(scatter);
        EditorSceneManager.MarkSceneDirty(scatter.gameObject.scene);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        var folder = System.IO.Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder(parent, folder);
    }

    private static string Sanitize(string value)
    {
        foreach (var invalid in System.IO.Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
        return value.Replace(' ', '_');
    }
}
