using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PrepareLambModels
{
    private const string CompletionKey = "Colourfur.LambModels.Prepared.v1";
    private const string MaterialsFolder = "Assets/Art/Materials";
    private static bool applying;

    private static readonly (string model, string texture, string[] slots)[] Variants =
    {
        ("Lamb_L", "Assets/Art/Lamb_L_Texture.png", new[] { "Material", "Material.002" }),
        ("Lamb_S", "Assets/Art/Lamb_S_Texture.png", new[] { "Material", "Material.003" })
    };

    static PrepareLambModels()
    {
        EditorApplication.delayCall += ApplyIfReady;
        EditorApplication.update += RetryUntilReady;
    }

    [MenuItem("Tools/Art/Prepare Lamb Models")]
    public static void ApplyAll()
    {
        if (applying) return;
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("Could not find URP/Lit or Standard shader for lamb materials.");
            return;
        }

        EnsureMaterialsFolder();
        applying = true;
        EditorApplication.update -= RetryUntilReady;
        foreach (var variant in Variants)
        {
            var modelPath = $"Assets/Art/{variant.model}.fbx";
            var materialPath = $"{MaterialsFolder}/{variant.model}_Material.mat";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(variant.texture);
            if (importer == null || texture == null)
            {
                Debug.LogError($"Lamb import incomplete for {variant.model}: importer={(importer != null)}, texture={(texture != null)}.");
                applying = false;
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = variant.model + "_Material" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            else if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(material);

            importer.globalScale = 1f;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialSearch = ModelImporterMaterialSearch.Local;
            foreach (var slot in variant.slots)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), material);
            importer.SaveAndReimport();

            var remaps = importer.GetExternalObjectMap();
            var mapped = variant.slots.All(slot => remaps.Any(pair =>
                pair.Key.type == typeof(Material) && pair.Key.name == slot && pair.Value == material));
            var importedAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
            var clipCount = importedAssets.OfType<AnimationClip>().Count(clip => !clip.name.StartsWith("__"));
            var hasAvatar = importedAssets.OfType<Avatar>().Any();
            Debug.Log($"{variant.model}: rig=Generic, avatar={hasAvatar}, clips={clipCount}, texture={texture.name}, material slots mapped={mapped}.");
            if (!mapped)
            {
                applying = false;
                return;
            }
        }

        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(CompletionKey, true);
        applying = false;
        Debug.Log("Both lamb FBXs are configured with their textures, Generic rigs, and imported animation clips.");
    }

    private static void ApplyIfReady()
    {
        if (EditorPrefs.GetBool(CompletionKey, false) || applying || !AssetsReady()) return;
        ApplyAll();
    }

    private static void RetryUntilReady()
    {
        if (EditorPrefs.GetBool(CompletionKey, false))
        {
            EditorApplication.update -= RetryUntilReady;
            return;
        }

        ApplyIfReady();
    }

    private static bool AssetsReady()
    {
        return Variants.All(variant =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{variant.model}.fbx") != null &&
            AssetDatabase.LoadAssetAtPath<Texture2D>(variant.texture) != null);
    }

    private static void EnsureMaterialsFolder()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder("Assets/Art", "Materials");
    }
}
