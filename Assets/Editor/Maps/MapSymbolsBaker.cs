using System.IO;
using UnityEditor;
using UnityEngine;

// SVGImporter rasterizes to one mip level. Generate a small, filtered runtime sheet so
// 14–36 px icons still retain their outlines. The editable SVG stays editor-only.
internal static class MapSymbolsBaker
{
    [MenuItem("Tools/Maps/Bake symbol sheet")]
    public static void Bake()
    {
        const string input = "Assets/Editor/Maps/MapSymbols.svg";
        const string output = "Assets/Maps/MapSymbols.png";
        var source = AssetDatabase.LoadAssetAtPath<Texture2D>(input);
        if (source == null)
            throw new System.InvalidOperationException("Import MapSymbols.svg as Texture2D with Preserve Viewport.");
        var previous = RenderTexture.active;
        var buffer = RenderTexture.GetTemporary(source.width, source.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(source, buffer);
            RenderTexture.active = buffer;
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            File.WriteAllBytes(output, copy.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
            Object.DestroyImmediate(copy);
        }

        AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(output);
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.mipMapBias = -.35f;
        importer.isReadable = false;
        importer.SaveAndReimport();
    }
}
