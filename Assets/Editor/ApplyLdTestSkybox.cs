using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ApplyLdTestSkybox
{
    private const string ExpectedScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string TexturePath = "Assets/Art/Skybox/LD_Test_Sky.png";
    private const string MaterialPath = "Assets/Art/Skybox/LD_Test_Skybox.mat";
    [MenuItem("Tools/Art/Build LD Test Mountains")]
    public static void BuildMountains()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ExpectedScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ExpectedScenePath} before building the surrounding mountains. Current scene: {scene.path}");
            return;
        }

        var terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        var ground = terrains.FirstOrDefault(t => t.name == "Ground_Terrain");
        var mountains = terrains.Where(t => t != ground).ToArray();
        if (ground == null || mountains.Length != 8 || mountains.Any(t => t.terrainData == null))
        {
            Debug.LogError($"Expected Ground_Terrain plus 8 mountain terrains in LD_test; found ground={(ground != null)}, mountains={mountains.Length}.");
            return;
        }

        var groundData = ground.terrainData;
        var groundPosition = ground.transform.position;
        var groundSize = groundData.size;
        var minX = groundPosition.x;
        var maxX = minX + groundSize.x;
        var minZ = groundPosition.z;
        var maxZ = minZ + groundSize.z;
        var baseline = groundPosition.y;
        var allBounds = new Bounds(groundPosition + new Vector3(groundSize.x, 0f, groundSize.z) * 0.5f,
            new Vector3(groundSize.x, groundSize.y, groundSize.z));
        var peaks = new[]
        {
            new Vector3(-135f, 0f, -119f), new Vector3(-5f, 0f, -119f), new Vector3(125f, 0f, -119f),
            new Vector3(-135f, 0f, 11f),                                  new Vector3(125f, 0f, 11f),
            new Vector3(-135f, 0f, 141f),  new Vector3(-5f, 0f, 141f),  new Vector3(125f, 0f, 141f)
        };

        foreach (var terrain in mountains)
        {
            var data = terrain.terrainData;
            var resolution = data.heightmapResolution;
            var terrainPosition = terrain.transform.position;
            var oldSize = data.size;
            var mountainHeight = Mathf.Max(oldSize.y, 40f);
            if (!Mathf.Approximately(oldSize.y, mountainHeight))
                data.size = new Vector3(oldSize.x, mountainHeight, oldSize.z);

            var heights = new float[resolution, resolution];
            for (var z = 0; z < resolution; z++)
            {
                var worldZ = terrainPosition.z + oldSize.z * z / (resolution - 1f);
                for (var x = 0; x < resolution; x++)
                {
                    var worldX = terrainPosition.x + oldSize.x * x / (resolution - 1f);
                    var nearestX = Mathf.Clamp(worldX, minX, maxX);
                    var nearestZ = Mathf.Clamp(worldZ, minZ, maxZ);
                    var outsideX = worldX - nearestX;
                    var outsideZ = worldZ - nearestZ;
                    var distance = Mathf.Sqrt(outsideX * outsideX + outsideZ * outsideZ);
                    var u = (nearestX - minX) / groundSize.x;
                    var v = (nearestZ - minZ) / groundSize.z;
                    var edgeHeight = baseline + groundData.GetInterpolatedHeight(u, v);

                    var rise = 3f + 8f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / 85f));
                    var peaksHeight = 0f;
                    for (var i = 0; i < peaks.Length; i++)
                    {
                        var dx = (worldX - peaks[i].x) / (i % 3 == 1 ? 43f : 38f);
                        var dz = (worldZ - peaks[i].z) / (i % 3 == 1 ? 48f : 40f);
                        var amplitude = 13f + (i * 7 % 5) * 1.25f;
                        peaksHeight += amplitude * Mathf.Exp(-0.5f * (dx * dx + dz * dz));
                    }

                    var wave = Mathf.Sin(worldX * 0.055f + Mathf.Sin(worldZ * 0.023f)) * Mathf.Cos(worldZ * 0.049f) * 1.25f;
                    var outsideFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / 24f));
                    var targetWorldHeight = edgeHeight + outsideFade * (rise + peaksHeight + wave);
                    heights[z, x] = Mathf.Clamp01((targetWorldHeight - terrainPosition.y) / mountainHeight);
                }
            }

            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            terrain.Flush();
            allBounds.Encapsulate(new Bounds(terrainPosition + new Vector3(oldSize.x, 0f, oldSize.z) * 0.5f,
                new Vector3(oldSize.x, mountainHeight, oldSize.z)));
            var minHeight = heights.Cast<float>().Min() * mountainHeight + terrainPosition.y;
            var maxHeight = heights.Cast<float>().Max() * mountainHeight + terrainPosition.y;
            Debug.Log($"LD mountain {terrain.name}: elevation {minHeight:F1}–{maxHeight:F1} m; heightmap {resolution}×{resolution}.");
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Frame(allBounds, true);
        Debug.Log("Built eight connected rolling mountain ranges around Ground_Terrain in LD_test; kept the pasture terrain intact.");
    }

    [MenuItem("Tools/Art/Apply LD Test Skybox")]
    public static void Apply()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ExpectedScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ExpectedScenePath} before applying this skybox. Current scene: {scene.path}");
            return;
        }

        var textureImporter = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
        if (textureImporter == null)
        {
            Debug.LogError($"Sky panorama not found: {TexturePath}");
            return;
        }

        textureImporter.textureType = TextureImporterType.Default;
        textureImporter.textureShape = TextureImporterShape.Texture2D;
        textureImporter.sRGBTexture = true;
        textureImporter.mipmapEnabled = true;
        textureImporter.maxTextureSize = 2048;
        textureImporter.wrapModeU = TextureWrapMode.Repeat;
        textureImporter.wrapModeV = TextureWrapMode.Clamp;
        textureImporter.SaveAndReimport();

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        var shader = Shader.Find("Skybox/Panoramic");
        if (texture == null || shader == null)
        {
            Debug.LogError("Could not load the sky panorama or Unity's Skybox/Panoramic shader.");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "LD_Test_Skybox" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Tint")) material.SetColor("_Tint", new Color(0.82f, 0.9f, 1f, 1f));
        if (material.HasProperty("_Exposure")) material.SetFloat("_Exposure", 0.6f);
        if (material.HasProperty("_Rotation")) material.SetFloat("_Rotation", 0f);
        if (material.HasProperty("_Mapping")) material.SetFloat("_Mapping", 1f);
        if (material.HasProperty("_ImageType")) material.SetFloat("_ImageType", 0f);
        material.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");

        RenderSettings.skybox = material;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 0.55f;
        RenderSettings.reflectionIntensity = 0.65f;
        var sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .FirstOrDefault(light => light.type == LightType.Directional);
        if (sun != null)
        {
            sun.intensity = 1.15f;
            sun.bounceIntensity = 0.7f;
            sun.useColorTemperature = true;
            sun.colorTemperature = 6000f;
            sun.color = Color.white;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            RenderSettings.sun = sun;
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        SceneView.RepaintAll();
        Debug.Log("Applied the blue cloudy panoramic skybox to LD_test.");
    }
}
