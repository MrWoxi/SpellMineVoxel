using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static BlockAtlasLayout;

// Build the array before ShaderGraphImporter (-902) resolves BlockShader's default texture.
[ScriptedImporter(6, "blocktextures", -903)]
public sealed class BlockTexturesImporter : ScriptedImporter
{
    [Serializable]
    sealed class Sources
    {
        public string atlas;
    }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        var sources = JsonUtility.FromJson<Sources>(File.ReadAllText(ctx.assetPath));
        string path = AssetDatabase.GUIDToAssetPath(sources.atlas);
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Missing PNG block atlas with GUID {sources.atlas}.");

        ctx.DependsOnSourceAsset(path);
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        try
        {
            if (!image.LoadImage(File.ReadAllBytes(path)))
                throw new InvalidDataException($"Cannot decode block atlas {path}.");

            int size = image.width / Columns;
            if (size == 0 || size * Columns != image.width || size * Rows != image.height)
                throw new InvalidDataException($"Expected a {Columns} by {Rows} grid of square tiles in {path}.");

            var array = new Texture2DArray(size, size, Columns * Rows, TextureFormat.RGBA32, true, false)
            {
                name = Path.GetFileNameWithoutExtension(ctx.assetPath),
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var atlas = image.GetPixels32();
            var tile = new Color32[size * size];
            for (int slice = 0; slice < array.depth; slice++)
            {
                // Slice zero is top-left. Unity pixel rows start at the bottom.
                int left = slice % Columns * size;
                int bottom = (Rows - 1 - slice / Columns) * size;
                for (int y = 0; y < size; y++)
                    Array.Copy(atlas, (bottom + y) * image.width + left, tile, y * size, size);
                array.SetPixels32(tile, slice);
            }
            array.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            ctx.AddObjectToAsset("BlockTextures", array);
            ctx.SetMainObject(array);
        }
        finally
        {
            DestroyImmediate(image);
        }
    }
}
