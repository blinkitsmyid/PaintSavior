using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class SaveLDTestSceneBatch
{
    private const string ScenePath = "Assets/Scenes/LD_Test/LD_test.unity";
    private const string CompletionKey = "Colourfur.LDTestScene.Saved.v1";

    static SaveLDTestSceneBatch()
    {
        EditorApplication.delayCall += SaveOpenSceneOnce;
    }

    private static void SaveOpenSceneOnce()
    {
        if (EditorPrefs.GetBool(CompletionKey, false)) return;

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) return;

        var saved = EditorSceneManager.SaveScene(scene);
        if (saved)
        {
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(CompletionKey, true);
            Debug.Log($"Saved active scene: {ScenePath}");
        }
        else
        {
            Debug.LogError($"Failed to save active scene: {ScenePath}");
        }
    }

    public static void Save()
    {
        if (!System.IO.File.Exists(ScenePath))
        {
            Debug.LogError($"Scene file not found: {ScenePath}");
            EditorApplication.Exit(2);
            return;
        }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorSceneManager.MarkSceneDirty(scene);
        var saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(saved ? $"Saved scene: {ScenePath}" : $"Failed to save scene: {ScenePath}");
        EditorApplication.Exit(saved ? 0 : 1);
    }
}
