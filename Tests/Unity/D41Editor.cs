using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Zatod.Animation;
using Zatod.Editor;
using Zatod.Heroes;
public static class D41Editor
{
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Requires Edit Mode.");
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        int checks = 0; void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        string path = SummonDataJson.AssetPath; byte[] before = File.ReadAllBytes(path);
        GameEditorWindow window = null;
        try
        {
            GameEditorWindow.OpenSummon(); window = EditorWindow.GetWindow<GameEditorWindow>();
            Check(window.rootVisualElement.Q("page-Summon") != null, "Missing Summon authoring tab");
            var draft = (SummonDefinition)typeof(GameEditorWindow).GetField("summonDraft",all).GetValue(window);
            int initial = draft.Heroes[0].Weight; draft.Heroes[0].Weight++;
            typeof(GameEditorWindow).GetMethod("Edited",all).Invoke(window,null);
            Check(window.hasUnsavedChanges,"Summon draft dirty flag");
            window.SaveConfig();
            var saved = JsonUtility.FromJson<SummonDefinition>(File.ReadAllText(path));
            Check(saved.Heroes[0].Weight == initial+1 && !window.hasUnsavedChanges,"Transactional pool save");
            new SummonCatalog(saved,HeroDataJson.LoadBundledCatalog());
            foreach (string image in Directory.GetFiles("Assets/Zatod/Resources/Zatod/UI/Summon/Native","*.png",SearchOption.AllDirectories))
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(image);
                Check(importer.textureType==TextureImporterType.Sprite && importer.spriteImportMode==SpriteImportMode.Single,"Sprite settings: "+image);
                Check(!importer.isReadable && importer.GetPlatformTextureSettings("iPhone").overridden && importer.GetPlatformTextureSettings("Android").overridden,"Mobile texture settings");
                Check(AssetDatabase.LoadAssetAtPath<Sprite>(image)!=null,"Missing native Sprite");
            }
            foreach(string effect in ZatodSummonImport.Effects)
            {
                var data=Resources.Load<TextAsset>("Zatod/"+effect+"/AtlasAnimation");
                var atlas=JsonUtility.FromJson<ZatodAtlasAnimationData>(data.text);
                Check(Math.Abs(atlas.TranslationScale-.9984f)<.0001f,"UI native coordinate scale");
            }
            return new{State="PASS",Checks=checks,PoolRows=saved.Heroes.Count};
        }
        finally
        {
            File.WriteAllBytes(path,before); AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            if(window!=null){window.DiscardChanges();window.Close();}
        }
    }
}
