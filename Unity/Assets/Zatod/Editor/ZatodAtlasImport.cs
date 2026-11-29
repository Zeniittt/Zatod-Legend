using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zatod.Animation;

namespace Zatod.Editor
{
    internal static class ZatodAtlasTextureSettings
    {
        internal static void Configure(TextureImporter texture)
        {
            texture.textureType=TextureImporterType.Default;texture.mipmapEnabled=false;texture.alphaIsTransparency=true;
            texture.sRGBTexture=true;texture.npotScale=TextureImporterNPOTScale.None;texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Bilinear;texture.maxTextureSize=4096;
            foreach(string platform in new[]{"Standalone","Android","iPhone"})
            {
                var settings=texture.GetPlatformTextureSettings(platform);settings.name=platform;settings.overridden=true;
                settings.maxTextureSize=4096;settings.format=platform=="Standalone"?TextureImporterFormat.BC7:TextureImporterFormat.ASTC_6x6;
                settings.textureCompression=TextureImporterCompression.Compressed;settings.compressionQuality=50;settings.crunchedCompression=false;
                texture.SetPlatformTextureSettings(settings);
            }
        }
    }
    public static class ZatodAtlasImport
    {
        public static string LegacyManifestPath(string resource)
        {
            string local="Assets/Zatod/Art/Imported/"+resource+"/bake-manifest.txt";
            return File.Exists(local)?local:Path.GetFullPath("../Legacy Animation Bake/Imported/"+resource+"/bake-manifest.txt");
        }
        public static void Apply()=>ApplyResources(null);
        public static int ApplyResources(string[] resources)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] sets=Directory.GetFiles("Assets/Zatod/Resources/Zatod","AnimationSet.txt",SearchOption.AllDirectories)
                .Select(p=>p.Replace('\\','/')).Where(p=>resources==null || resources.Contains(Path.GetFileName(Path.GetDirectoryName(p)))).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            // Validate all inputs before moving any of the old build dependencies.
            foreach(string path in sets)
            {
                var set=JsonUtility.FromJson<HeroAnimationSetData>(File.ReadAllText(path));
                if(string.IsNullOrEmpty(set.AtlasResource))throw new InvalidOperationException("Export part atlases before import: "+path);
                string folder=Path.GetDirectoryName(path).Replace('\\','/');
                var timeline=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/AtlasAnimation.txt");
                if(timeline==null || JsonUtility.FromJson<ZatodAtlasAnimationData>(timeline.text).Version!=1 || AssetImporter.GetAtPath(folder+"/PartsAtlas.png")==null)
                    throw new InvalidDataException("Missing or invalid native atlas: "+path);
                var texture=(TextureImporter)AssetImporter.GetAtPath(folder+"/PartsAtlas.png");
                if(texture.textureType!=TextureImporterType.Default || texture.mipmapEnabled || texture.maxTextureSize!=4096 ||
                    new[]{"Standalone","Android","iPhone"}.Any(platform=>{var s=texture.GetPlatformTextureSettings(platform);return !s.overridden || s.maxTextureSize!=4096 || s.format!=(platform=="Standalone"?TextureImporterFormat.BC7:TextureImporterFormat.ASTC_6x6);}))
                {ZatodAtlasTextureSettings.Configure(texture);texture.SaveAndReimport();}
            }
            const string materialPath="Assets/Zatod/Resources/Zatod/Atlas/AtlasSprite.mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(materialPath)==null)
            {
                var shader=Shader.Find("Zatod/Atlas Puppet");if(shader==null)throw new InvalidOperationException("Atlas shader was not imported.");
                AssetDatabase.CreateAsset(new Material(shader){name="AtlasSprite"},materialPath);
            }
            foreach(string path in sets)
            {
                string folder=Path.GetDirectoryName(path).Replace('\\','/'),resource=Path.GetFileName(folder);
                string legacy="Assets/Zatod/Art/LegacyBaked/"+resource;
                var old=Directory.GetFiles(folder).Where(p=>p.EndsWith(".prefab",StringComparison.Ordinal) || p.EndsWith(".controller",StringComparison.Ordinal) || p.EndsWith(".anim",StringComparison.Ordinal)).Select(p=>p.Replace('\\','/')).ToList();
                if(AssetDatabase.IsValidFolder(folder+"/Animations"))old.Add(folder+"/Animations");
                foreach(string from in old)
                {
                    bool prefab=from.EndsWith(".prefab",StringComparison.Ordinal);
                    if(prefab && AssetDatabase.LoadAssetAtPath<GameObject>(from).GetComponent<Zatod.Presentation.ZatodBattleSprite>()!=null)continue;
                    EnsureFolder(legacy);
                    string to=legacy+"/"+Path.GetFileName(from);
                    if(AssetDatabase.LoadMainAssetAtPath(to)!=null)throw new IOException("Refusing to overwrite legacy asset: "+to);
                    string error=AssetDatabase.MoveAsset(from,to);if(!string.IsNullOrEmpty(error))throw new IOException(error);
                    if(!prefab)continue;
                    CreateBody(from,"Zatod/"+resource+"/AnimationSet");
                }
            }
            // Some later imports had a BodyPrefabResource string but only generated
            // their animation set. Keep every existing catalog reference resolvable.
            var catalog=Zatod.Heroes.HeroDataJson.LoadBundledCatalog();
            foreach(var definition in catalog.Data.Heroes.Cast<Zatod.Heroes.CombatantDefinition>().Concat(catalog.Data.Monsters))
            {
                if(string.IsNullOrEmpty(definition.BodyPrefabResource) || string.IsNullOrEmpty(definition.AnimationSetResource))continue;
                string resource=Path.GetFileName(Path.GetDirectoryName(definition.AnimationSetResource));
                if(resources!=null && !resources.Contains(resource))continue;
                string prefab="Assets/Zatod/Resources/"+definition.BodyPrefabResource+".prefab";
                if(AssetDatabase.LoadAssetAtPath<GameObject>(prefab)!=null)continue;
                EnsureFolder(Path.GetDirectoryName(prefab).Replace('\\','/'));CreateBody(prefab,definition.AnimationSetResource);
            }
            AssetDatabase.SaveAssets();return sets.Length;
        }
        static void CreateBody(string path,string resource)
        {
            var body=new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var sprite=body.AddComponent<Zatod.Presentation.ZatodBattleSprite>();var serialized=new SerializedObject(sprite);
                serialized.FindProperty("autoplayResource").stringValue=resource;serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(body,path);File.WriteAllText(path,File.ReadAllText(path).Replace("m_Name: \n","m_Name:\n"));
            }
            finally{UnityEngine.Object.DestroyImmediate(body);}
        }
        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
    }
}
