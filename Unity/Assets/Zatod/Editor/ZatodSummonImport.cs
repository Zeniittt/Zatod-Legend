using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zatod.Editor
{
    public static class ZatodSummonImport
    {
        public static readonly string[] Effects = { "eff_UI_SummonCircle_OpenCard", "eff_UI_SummonCircle_OpenCard_green", "eff_UI_SummonCircle_OpenCard_blue", "eff_UI_SummonCircle_OpenCard_purple", "eff_UI_SummonCircle_OpenCard_gold", "eff_UI_SummonCircle_Light" };
        [MenuItem("Zatod/Import/Summon native assets")]
        public static void Apply()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string path in Directory.GetFiles("Assets/Zatod/Resources/Zatod/UI/Summon/Native", "*.png", SearchOption.AllDirectories))
            {
                var texture = (TextureImporter)AssetImporter.GetAtPath(path);
                ZatodAtlasTextureSettings.Configure(texture);
                texture.textureType = TextureImporterType.Sprite; texture.spriteImportMode = SpriteImportMode.Single;
                texture.spritePixelsPerUnit = 100; texture.isReadable = false;
                texture.SaveAndReimport();
            }
            ZatodAtlasImport.ApplyResources(Effects);
            AssetDatabase.SaveAssets();
        }
    }
}
