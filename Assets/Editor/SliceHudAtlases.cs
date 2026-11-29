using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>Imports and slices transparent UI atlases placed in Assets/Art/2d.</summary>
public static class SliceHudAtlases
{
    private const string SourceFolder = "Assets/Art/2d";
    private static bool autoRunScheduled;

    [InitializeOnLoadMethod]
    private static void ScheduleInitialSlice()
    {
        if (autoRunScheduled) return;
        autoRunScheduled = true;
        EditorApplication.delayCall += () =>
        {
            if (Directory.Exists(SourceFolder) && Directory.GetFiles(SourceFolder, "*.png").Length > 0)
                SliceAtlases();
        };
    }

    [MenuItem("Tools/Art/Slice UI Atlases in Art-2d")]
    public static void SliceAtlases()
    {
        var paths = Directory.GetFiles(SourceFolder, "*.png", SearchOption.TopDirectoryOnly)
            .Select(p => p.Replace('\\', '/'))
            .ToArray();

        if (paths.Length == 0)
        {
            Debug.LogWarning($"No PNG atlases found in {SourceFolder}.");
            return;
        }

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var path in paths)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        foreach (var path in paths) SliceOne(path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"UI atlas slicing complete. {paths.Length} atlases processed.");
    }

    private static void SliceOne(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (importer == null || texture == null)
        {
            Debug.LogError($"Cannot read atlas texture: {path}");
            return;
        }

        var pixels = texture.GetPixels32();
        int width = texture.width, height = texture.height;
        var visited = new bool[pixels.Length];
        var rects = new List<Rect>();
        const byte alphaThreshold = 8;

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int start = y * width + x;
            if (visited[start] || pixels[start].a <= alphaThreshold) continue;

            int minX = x, maxX = x, minY = y, maxY = y;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            visited[start] = true;

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int px = i % width, py = i / width;
                minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
                minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
                Visit(px - 1, py); Visit(px + 1, py); Visit(px, py - 1); Visit(px, py + 1);
            }

            // Ignore isolated transparent-edge noise while preserving the full visible bounds.
            if (maxX - minX + 1 >= 4 && maxY - minY + 1 >= 4)
                rects.Add(new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));

            void Visit(int nx, int ny)
            {
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) return;
                int ni = ny * width + nx;
                if (visited[ni] || pixels[ni].a <= alphaThreshold) return;
                visited[ni] = true;
                queue.Enqueue(ni);
            }
        }

        rects = MergeNear(rects, 3f);
        var nameCounts = new Dictionary<string, int>();
        var sprites = rects.Select(r =>
        {
            string baseName = $"{Path.GetFileNameWithoutExtension(path)}_{Mathf.RoundToInt(r.center.x)}_{Mathf.RoundToInt(r.center.y)}";
            nameCounts.TryGetValue(baseName, out int n);
            nameCounts[baseName] = n + 1;
            return new SpriteRect
            {
                name = n == 0 ? baseName : $"{baseName}_{n + 1}",
                rect = r,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }).ToArray();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        provider.SetSpriteRects(sprites);
        provider.Apply();
        importer.SaveAndReimport();
        Debug.Log($"Sliced {path}: {sprites.Length} separate sprites.");
    }

    private static List<Rect> MergeNear(List<Rect> rects, float gap)
    {
        bool changed;
        do
        {
            changed = false;
            for (int i = 0; i < rects.Count && !changed; i++)
            for (int j = i + 1; j < rects.Count; j++)
            {
                var a = rects[i]; var b = rects[j];
                var expanded = new Rect(a.xMin - gap, a.yMin - gap, a.width + gap * 2, a.height + gap * 2);
                if (!expanded.Overlaps(b)) continue;
                rects[i] = Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                    Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
                rects.RemoveAt(j); changed = true; break;
            }
        } while (changed);
        return rects.OrderByDescending(r => r.center.y).ThenBy(r => r.xMin).ToList();
    }
}
