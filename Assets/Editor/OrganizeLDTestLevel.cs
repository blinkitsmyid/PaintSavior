using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OrganizeLDTestLevel
{
    private const string ScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string SkyboxPath = "Assets/Art/Skybox/LD_Test_Skybox.mat";

    [MenuItem("Tools/Art/Organize LD Test Level under LD")]
    public static void Organize()
    {
        var scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"Open {ScenePath} before organizing the level. Current scene: {scene.path}");
            return;
        }

        var ld = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "LD");
        if (ld == null)
        {
            Debug.LogError("Could not find the root GameObject named LD.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(ld, "Organize LD Test Level");
        var allRoots = scene.GetRootGameObjects();
        var selected = allRoots.Where(IsLevelObject).ToArray();
        foreach (var go in selected)
        {
            if (go == ld || go.transform.IsChildOf(ld.transform))
                continue;
            Undo.SetTransformParent(go.transform, ld.transform, "Group level environment under LD");
        }

        var levelEnvironment = ld.GetComponent<LDLevelEnvironment>();
        if (levelEnvironment == null)
            levelEnvironment = Undo.AddComponent<LDLevelEnvironment>(ld);

        var skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
        var sun = ld.GetComponentsInChildren<Light>(true).FirstOrDefault(light => light.type == LightType.Directional);
        var serialized = new SerializedObject(levelEnvironment);
        serialized.FindProperty("skybox").objectReferenceValue = skybox;
        serialized.FindProperty("sun").objectReferenceValue = sun;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        levelEnvironment.Apply();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Organized LD level: grouped {selected.Length} environment roots under LD and assigned skybox {(skybox != null ? skybox.name : "(missing)")} plus directional light {(sun != null ? sun.name : "(missing)")}.");
    }

    private static bool IsLevelObject(GameObject go)
    {
        if (go.name == "LD") return false;
        if (go.GetComponent<Terrain>() != null) return true;
        if (go.name == "LDTest_CartoonLake" ||
            go.name == "LDTest_LakeWadingBoundary" ||
            go.name == "Ground_Terrain_Boundaries" ||
            go.name == "Global Volume") return true;

        return go.GetComponentsInChildren<Light>(true).Any(light => light.type == LightType.Directional)
            && go.name.IndexOf("Directional", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
