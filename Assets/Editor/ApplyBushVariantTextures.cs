using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ApplyBushVariantTextures
{
    private const string CompletionKey = "Colourfur.BushVariants.MaterialRemaps.v1";
    private const string MenuPath = "Tools/Art/Apply Bush Variant Textures";

    private static readonly (string model, string sourceMaterial)[] Variants =
    {
        ("Bush_Aqua", "Material.005"),
        ("Bush_Blue", "Material.009"),
        ("Bush_Green", "Material.002"),
        ("Bush_Pink", "Material.006"),
        ("Bush_Purple", "Material.007"),
        ("Bush_Red", "Material.002"),
        ("Bush_Yellow", "Material.003")
    };

    static ApplyBushVariantTextures()
    {
        EditorApplication.delayCall += ApplyIfNeeded;
    }

    [MenuItem(MenuPath)]
    public static void ApplyAll()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("Could not find URP/Lit or Standard shader for bush materials.");
            return;
        }

        EnsureFolder("Assets/Art/Bushes_Berry/Materials");
        foreach (var variant in Variants)
        {
            var modelPath = $"Assets/Art/Bushes_Berry/{variant.model}.fbx";
            var texturePath = $"Assets/Art/Bushes_Berry/Textures/{variant.model}_Texture.png";
            var materialPath = $"Assets/Art/Bushes_Berry/Materials/{variant.model}.mat";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (importer == null || texture == null)
            {
                Debug.LogError($"Bush import incomplete for {variant.model}: modelImporter={(importer != null)}, texture={(texture != null)}.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = variant.model };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            else if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material);

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialSearch = ModelImporterMaterialSearch.Local;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), variant.sourceMaterial), material);
            importer.SaveAndReimport();

            var mapped = importer.GetExternalObjectMap().Any(pair =>
                pair.Key.type == typeof(Material) && pair.Key.name == variant.sourceMaterial && pair.Value == material);
            Debug.Log($"{variant.model}: {variant.sourceMaterial} -> {texture.name}; remap confirmed={mapped}.");
            if (!mapped) return;
        }

        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(CompletionKey, true);
        Debug.Log("All bush FBXs now have individual texture materials and matching FBX material remaps.");
    }

    private static void ApplyIfNeeded()
    {
        if (EditorPrefs.GetBool(CompletionKey, false)) return;
        if (Variants.Any(variant =>
                AssetImporter.GetAtPath($"Assets/Art/Bushes_Berry/{variant.model}.fbx") == null ||
                AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Bushes_Berry/Textures/{variant.model}_Texture.png") == null))
            return;

        ApplyAll();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        AssetDatabase.CreateFolder("Assets/Art/Bushes_Berry", "Materials");
    }
}
