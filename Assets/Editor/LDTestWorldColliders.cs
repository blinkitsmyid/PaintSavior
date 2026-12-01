using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class LDTestWorldColliders
{
    private const string ScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string GroundName = "Ground_Terrain";
    private const string LakeName = "LDTest_CartoonLake";
    private const string LakeBoundaryName = "LDTest_LakeWadingBoundary";
    private const string GroundBoundaryName = "Ground_Terrain_Boundaries";
    private const int LakeWallSegments = 96;
    private const float LakeEdgeInset = 2f;
    private const float LakeWallHeight = 6f;
    private const float WallThickness = 0.45f;
    private const float TerrainWallThickness = 0.8f;

    [MenuItem("Tools/Art/Build LD Test Collision Boundaries")]
    public static void BuildBoundaries()
    {
        var scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ScenePath} before building the collision boundaries. Current scene: {scene.path}");
            return;
        }

        var ground = Array.Find(UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None),
            terrain => terrain.name == GroundName && terrain.terrainData != null);
        var lake = GameObject.Find(LakeName);
        if (ground == null || lake == null)
        {
            Debug.LogError($"Could not find {GroundName} and {LakeName} in {ScenePath}.");
            return;
        }

        BuildLakeBoundary(lake, scene);
        BuildTerrainBoundaries(ground, scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Built a 2 m inset lake barrier and four impassable walls around Ground_Terrain. Box colliders block characters and carved NavMesh obstacles block sheep routes.");
    }

    private static void BuildLakeBoundary(GameObject lake, Scene scene)
    {
        var oldRoot = GameObject.Find(LakeBoundaryName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        var root = new GameObject(LakeBoundaryName);
        Undo.RegisterCreatedObjectUndo(root, "Build lake wading boundary");
        SceneManager.MoveGameObjectToScene(root, scene);
        var center = lake.transform.position;
        var previous = GetInsetPoint(lake.transform, 0f, LakeEdgeInset);
        for (var i = 0; i < LakeWallSegments; i++)
        {
            var angle = (i + 1) * Mathf.PI * 2f / LakeWallSegments;
            var next = GetInsetPoint(lake.transform, angle, LakeEdgeInset);
            var tangent = next - previous;
            var length = tangent.magnitude;
            var midpoint = (previous + next) * 0.5f;
            var segment = CreateWallSegment(root.transform, $"WadingWall_{i + 1:000}",
                new Vector3(midpoint.x, center.y + 0.25f, midpoint.z),
                Mathf.Atan2(-tangent.z, tangent.x) * Mathf.Rad2Deg,
                new Vector3(length + 0.2f, LakeWallHeight, WallThickness));
            segment.layer = 0;
            previous = next;
        }
    }

    private static Vector3 GetInsetPoint(Transform lake, float angle, float inset)
    {
        var shoreline = 1f + 0.055f * Mathf.Sin(angle * 3f + 0.4f)
                           + 0.032f * Mathf.Sin(angle * 5f - 1.1f)
                           + 0.018f * Mathf.Cos(angle * 9f + 0.8f);
        var local = new Vector3(18f * Mathf.Cos(angle) * shoreline, 0f, 13f * Mathf.Sin(angle) * shoreline);
        var edge = lake.TransformPoint(local);
        var radial = Vector3.ProjectOnPlane(edge - lake.position, Vector3.up).normalized;
        return edge - radial * inset;
    }

    private static void BuildTerrainBoundaries(Terrain terrain, Scene scene)
    {
        var oldRoot = GameObject.Find(GroundBoundaryName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        var root = new GameObject(GroundBoundaryName);
        Undo.RegisterCreatedObjectUndo(root, "Build central terrain boundaries");
        SceneManager.MoveGameObjectToScene(root, scene);

        var position = terrain.transform.position;
        var size = terrain.terrainData.size;
        var height = size.y + 20f;
        var centerY = position.y + size.y * 0.5f;
        var half = TerrainWallThickness * 0.5f;
        var overrun = TerrainWallThickness;

        CreateWallSegment(root.transform, "WestBoundary",
            new Vector3(position.x + half, centerY, position.z + size.z * 0.5f), 0f,
            new Vector3(TerrainWallThickness, height, size.z + overrun * 2f));
        CreateWallSegment(root.transform, "EastBoundary",
            new Vector3(position.x + size.x - half, centerY, position.z + size.z * 0.5f), 0f,
            new Vector3(TerrainWallThickness, height, size.z + overrun * 2f));
        CreateWallSegment(root.transform, "SouthBoundary",
            new Vector3(position.x + size.x * 0.5f, centerY, position.z + half), 0f,
            new Vector3(size.x + overrun * 2f, height, TerrainWallThickness));
        CreateWallSegment(root.transform, "NorthBoundary",
            new Vector3(position.x + size.x * 0.5f, centerY, position.z + size.z - half), 0f,
            new Vector3(size.x + overrun * 2f, height, TerrainWallThickness));
    }

    private static GameObject CreateWallSegment(Transform parent, string name, Vector3 position, float yaw, Vector3 size)
    {
        var wall = new GameObject(name, typeof(BoxCollider), typeof(NavMeshObstacle));
        Undo.RegisterCreatedObjectUndo(wall, "Create impassable boundary segment");
        wall.transform.SetParent(parent, false);
        wall.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        var collider = wall.GetComponent<BoxCollider>();
        collider.center = Vector3.zero;
        collider.size = size;

        var obstacle = wall.GetComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = collider.center;
        obstacle.size = collider.size;
        obstacle.carving = true;
        return wall;
    }
}
