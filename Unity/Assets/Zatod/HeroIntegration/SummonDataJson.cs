using System;
using System.IO;
using UnityEngine;

namespace Zatod.Heroes
{
    public static class SummonDataJson
    {
        public const string AssetPath = "Assets/Zatod/Resources/Data/Summon.txt";
        public static SummonCatalog Load(HeroCatalog heroes)
        {
            var asset = Resources.Load<TextAsset>("Data/Summon");
            if (asset == null) throw new FileNotFoundException("Missing summon config: " + AssetPath);
            return new SummonCatalog(JsonUtility.FromJson<SummonDefinition>(asset.text), heroes);
        }
    }
}
