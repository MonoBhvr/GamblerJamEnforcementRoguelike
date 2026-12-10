using System.Collections.Generic;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEngine;

public static class PursuitArenaDungeonSetup
{
    private const string Folder = "Assets/Sprites/Dungeon/";
    private const string DefinitionPath = "Assets/CustomTerrain/PursuitArena.asset";

    public static void Apply()
    {
        var floor = LoadSprites("DungeonFloor", 1);
        var wall = LoadSprites("DungeonWall", 1);
        var definition = AssetDatabase.LoadAssetAtPath<LayeredTerrainDefinition>(DefinitionPath);
        foreach (var layer in definition.Layers)
        {
            var textures = layer.textures;
            float tile = layer.name == "Walls" ? 2f : 4f;
            textures.tileSize = new Vector2(tile, tile);
            textures.flipVariation = false;
            textures.alphaCutoff = 0.5f;
            textures.smooth = false;
            textures.seed = 5;
            textures.sprites = new List<Sprite>(layer.name == "Walls" ? wall : floor);
        }
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
    }

    private static List<Sprite> LoadSprites(string prefix, int count)
    {
        var result = new List<Sprite>();
        for (int i = 0; i < count; i++)
        {
            string path = Folder + prefix + i + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
            result.Add(AssetDatabase.LoadAssetAtPath<Sprite>(path));
        }
        return result;
    }
}
