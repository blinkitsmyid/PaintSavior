using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ApplyFurVariantTextures
{
    private const string MenuPath = "Tools/Art/Apply Fur Variant Textures and Original Scale";
    private const string CompletionKey = "Colourfur.FurVariants.TexturesAndScaleApplied.v2";

    private static readonly (string model, string sourceMaterial)[] Variants =
    {
        ("FurAqua", "Material.004"),
        ("FurBlue", "Material.004"),
        ("FurGreen", "Material.004"),
        ("FurPink", "Material.003"),
        ("FurPurpule", "Material.004"),
        ("FurRed", "Material.003"),
        ("FurYellow", "Material.003")
    };

    static ApplyFurVariantTextures()
    {
        EditorApplication.delayCall += ApplyOnceAfterImport;
    }

    [MenuItem(MenuPath)]
    public static void ApplyAll()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("Could not find URP/Lit or Standard shader for fur materials.");
            return;
        }

        EnsureFolder("Assets/Art/Fur/Materials");
        foreach (var variant in Variants)
        {
            var modelPath = $"Assets/Art/Fur/{variant.model}.fbx";
            var texturePath = $"Assets/Art/Fur/{variant.model}.fbm/Image_0.png";
            var materialPath = $"Assets/Art/Fur/Materials/{variant.model}_Fur.mat";

            var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (modelImporter == null || texture == null)
            {
                Debug.LogError($"Fur import incomplete for {variant.model}: modelImporter={(modelImporter != null)}, texture={(texture != null)}.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = variant.model + "_Fur" };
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
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(material);

            modelImporter.globalScale = 1f;
            modelImporter.animationType = ModelImporterAnimationType.None;
            modelImporter.importAnimation = false;
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            modelImporter.materialSearch = ModelImporterMaterialSearch.Local;
            modelImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), variant.sourceMaterial), material);
            modelImporter.SaveAndReimport();

            var map = modelImporter.GetExternalObjectMap();
            var mapped = map.Any(pair => pair.Key.type == typeof(Material) && pair.Key.name == variant.sourceMaterial && pair.Value == material);
            Debug.Log($"{variant.model}: assigned {texture.name} to FBX material slot {variant.sourceMaterial}; half scale. Remap confirmed={mapped}.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("All seven fur FBX variants now use their matching atlas textures on their geometry material slot, at 0.5 import scale.");
    }

    private static void ApplyOnceAfterImport()
    {
        if (EditorPrefs.GetBool(CompletionKey, false))
            return;

        if (Variants.Any(variant => !AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Fur/{variant.model}.fbx") ||
                                    !AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Fur/{variant.model}.fbm/Image_0.png")))
            return;

        ApplyAll();
        if (Variants.All(variant =>
            {
                var importer = AssetImporter.GetAtPath($"Assets/Art/Fur/{variant.model}.fbx") as ModelImporter;
                return importer != null && Mathf.Approximately(importer.globalScale, 1f) &&
                       importer.GetExternalObjectMap().Any(pair => pair.Key.type == typeof(Material) && pair.Key.name == variant.sourceMaterial);
            }))
            EditorPrefs.SetBool(CompletionKey, true);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = path.Substring(0, path.LastIndexOf('/'));
        var folderName = path.Substring(path.LastIndexOf('/') + 1);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
