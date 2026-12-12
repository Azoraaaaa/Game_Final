using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Rebuild only the selected region. No Play Mode, lighting, camera, scene save or
// PlayerPrefs dependencies. Upper and lower cutaways sample the exact same grid.
public static class MapAtlasBaker
{
    private const string Menu = "Tools/Maps/Bake selected region";
    private const int Resolution = 2048;

    [MenuItem(Menu, true)]
    private static bool CanBake() => !EditorApplication.isPlayingOrWillChangePlaymode && Selection.activeObject is MapAtlas;

    [MenuItem(Menu)]
    private static void BakeSelection() => Bake((MapAtlas)Selection.activeObject);

    public static void Bake(MapAtlas atlas)
    {
        var source = atlas.terrainSource;
        if (source == null) throw new InvalidOperationException($"Assign Terrain Data on {atlas.name} before baking.");
        int profile = (int)atlas.survey;
        var rect = atlas.Bounds;
        var center = profile == 3 ? Vector2.zero : new Vector2(150, 150);
        if (rect.size != new Vector2(source.size.x, source.size.z) || rect.center != center ||
            rect.width != 300 || rect.height != 300)
            throw new InvalidOperationException("Survey paths and terrain bounds differ. Recheck the XZ origin and span.");

        int n = source.heightmapResolution;
        var heights = source.GetHeights(0, 0, n, n);
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++) heights[z, x] = heights[z, x] * source.size.y + atlas.terrainBaseY;

        string stem = Path.ChangeExtension(AssetDatabase.GetAssetPath(atlas), null);
        var low = Write(stem + ".jpg", heights, atlas, false);
        var high = profile == 1 ? null : Write(stem + "-Upper.jpg", heights, atlas, true);
        var data = new SerializedObject(atlas);
        data.FindProperty("lower").objectReferenceValue = low;
        data.FindProperty("upper").objectReferenceValue = high;
        data.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(atlas);
        Debug.Log($"Baked {atlas.name} at {Resolution} px from {source.name}.", atlas);
    }

    private static Texture2D Write(string path, float[,] heights, MapAtlas atlas, bool upper)
    {
        var plate = new ReliefPlate(heights, (int)atlas.survey, upper, Resolution, 300, atlas.SurveyTrails);
        var image = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
        try
        {
            image.SetPixels32(plate.Bake());
            image.Apply(false);
            // Opaque relief contains fine stipple. JPEG keeps these generated source
            // assets small; the runtime samples BC7 with mipmaps, never the source file.
            File.WriteAllBytes(path, image.EncodeToJPG(95));
        }
        finally { UnityEngine.Object.DestroyImmediate(image); }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = Resolution;
        importer.filterMode = FilterMode.Trilinear;
        importer.mipmapEnabled = true;
        importer.isReadable = false;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        var desktop = importer.GetPlatformTextureSettings("Standalone");
        desktop.overridden = true;
        desktop.format = TextureImporterFormat.BC7;
        desktop.maxTextureSize = Resolution;
        importer.SetPlatformTextureSettings(desktop);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
