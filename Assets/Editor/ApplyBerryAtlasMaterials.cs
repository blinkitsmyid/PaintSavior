using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ApplyBerryAtlasMaterials
{
    private const string CompletionKey = "Colourfur.BerryAtlas.MaterialRemaps.v1";
    private const string MenuPath = "Tools/Art/Apply Berry Atlas Materials";
    private const string AtlasPath = "Assets/Art/Berries/Meshy_AI_Rainbow_Gems_20261129_texture.png";
    private static readonly string[] Models =
    {
        "Berrie_Aqua", "Berrie_Blue", "Berrie_Green", "Berrie_Pink",
        "Berrie_Purpule", "Berrie_Red", "Berrie_Yellow"
    };
    private static readonly string[] MaterialSlots = { "Material", "Material.001" };
    private static bool applying;

    static ApplyBerryAtlasMaterials()
    {
        EditorApplication.delayCall += ApplyIfNeeded;
        EditorApplication.update += RetryUntilAssetsReady;
    }

    [MenuItem(MenuPath)]
    public static void ApplyAll()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        if (shader == null || atlas == null)
        {
            Debug.LogError($"Berry atlas setup incomplete: shader={(shader != null)}, atlas={(atlas != null)}.");
            return;
        }

        EnsureFolder("Assets/Art/Berries/Materials");
        foreach (var model in Models)
        {
            var modelPath = $"Assets/Art/Berries/{model}.fbx";
            var materialPath = $"Assets/Art/Berries/Materials/{model}_Atlas.mat";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"Berry model not imported: {modelPath}");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = model + "_Atlas" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", atlas);
            else if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", atlas);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(material);

            importer.globalScale = 5f;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialSearch = ModelImporterMaterialSearch.Local;
            foreach (var slot in MaterialSlots)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), material);
            importer.SaveAndReimport();

            var remaps = importer.GetExternalObjectMap();
            var confirmed = MaterialSlots.All(slot => remaps.Any(pair =>
                pair.Key.type == typeof(Material) && pair.Key.name == slot && pair.Value == material));
            Debug.Log($"{model}: rainbow atlas assigned to both FBX material slots; remaps confirmed={confirmed}.");
            if (!confirmed) return;
        }

        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(CompletionKey, true);
        Debug.Log("Rainbow atlas materials are assigned to all seven berry FBX variants.");
    }

    private static void ApplyIfNeeded()
    {
        if (EditorPrefs.GetBool(CompletionKey, false) || applying) return;
        if (!AssetsReady()) return;

        applying = true;
        EditorApplication.update -= RetryUntilAssetsReady;
        ApplyAll();
        applying = false;
    }

    private static void RetryUntilAssetsReady()
    {
        if (EditorPrefs.GetBool(CompletionKey, false))
        {
            EditorApplication.update -= RetryUntilAssetsReady;
            return;
        }

        if (AssetsReady()) ApplyIfNeeded();
    }

    private static bool AssetsReady()
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath) &&
               Models.All(model => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Berries/{model}.fbx"));
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        AssetDatabase.CreateFolder("Assets/Art/Berries", "Materials");
    }
}
