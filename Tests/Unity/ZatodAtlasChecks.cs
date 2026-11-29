using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using Zatod.Animation;
using Zatod.Presentation;

public static class ZatodAtlasChecks
{
    public static object Run(string report)
    {
        if(!Application.dataPath.Contains("/Artifacts/"))throw new InvalidOperationException("Use an isolated validation project.");
        var output=Path.GetDirectoryName(Path.GetFullPath(report));Directory.CreateDirectory(output);
        var sets=Directory.GetFiles("Assets/Zatod/Resources/Zatod","AnimationSet.txt",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        var rows=new List<object>();int actionCount=0,frameCount=0,maxQuads=0;
        foreach(string path in sets)
        {
            var set=JsonUtility.FromJson<HeroAnimationSetData>(File.ReadAllText(path));
            if(string.IsNullOrEmpty(set.AtlasResource))throw new Exception("Baked set remains: "+path);
            var geometry=new ZatodAtlasGeometry(set.AtlasResource);
            string texturePath="Assets/Zatod/Resources/"+geometry.Data.TextureResource+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            if(geometry.Texture.width%4!=0 || geometry.Texture.height%4!=0 || geometry.Texture.format!=TextureFormat.ASTC_6x6 || importer.mipmapEnabled || importer.npotScale!=TextureImporterNPOTScale.None)throw new Exception("Texture import mismatch: "+path);
            foreach(string platform in new[]{"Standalone","Android","iPhone"})
            {var settings=importer.GetPlatformTextureSettings(platform);if(!settings.overridden || settings.format!=(platform=="Standalone"?TextureImporterFormat.BC7:TextureImporterFormat.ASTC_6x6))throw new Exception("Platform compression mismatch");}
            var go=new GameObject("Verify atlas world");var ui=new GameObject("Verify atlas UI",typeof(RectTransform));
            try
            {
                var sprite=go.AddComponent<ZatodBattleSprite>();sprite.Initialize("Zatod/"+Path.GetFileName(Path.GetDirectoryName(path))+"/AnimationSet");
                var graphic=ui.AddComponent<ZatodAtlasGraphic>();graphic.Initialize(set.AtlasResource);
                int localFrames=0,localQuads=0;
                foreach(var clip in set.Clips)
                {
                    var action=geometry.Data.Actions.Single(a=>a.Name==clip.State);
                    if(action.Frames.Length!=clip.SourceFrames.Count || Math.Abs(action.Frames.Length/action.Fps-clip.DurationSeconds)>1e-4)throw new Exception("Timing mismatch: "+path+"/"+clip.State);
                    for(int frame=0;frame<action.Frames.Length;frame++)
                    {
                        geometry.Sample(clip.State,frame);
                        int expected=action.Frames[frame].Poses.Count(p=>p.Alpha!=0 && Mathf.Abs(p.A*p.D-p.B*p.C)>=1e-10f);
                        if(geometry.Vertices.Count!=expected*4 || geometry.Triangles.Count!=expected*6)throw new Exception("Missing native parts");
                        foreach(var uv in geometry.Uvs)if(uv.x<0 || uv.x>1 || uv.y<0 || uv.y>1)throw new Exception("Atlas UV outside texture");
                        foreach(var vertex in geometry.Vertices)
                            if(!float.IsFinite(vertex.x) || !float.IsFinite(vertex.y) || vertex.x<geometry.LocalBounds.min.x-.0001f || vertex.x>geometry.LocalBounds.max.x+.0001f || vertex.y<geometry.LocalBounds.min.y-.0001f || vertex.y>geometry.LocalBounds.max.y+.0001f)throw new Exception("Native affine bounds mismatch: "+path);
                        localFrames++;localQuads=Math.Max(localQuads,expected);
                    }
                    foreach(int frame in new[]{0,action.Frames.Length/2,action.Frames.Length-1}.Distinct())
                    {
                        float time=clip.FrameTimes[frame]+.000001f;sprite.Sample(clip.State,time,true,1);
                        var puppet=go.GetComponentInChildren<ZatodAtlasPuppet>();
                        if(puppet.CurrentFrame!=frame)throw new Exception("World clock mismatch: "+path+"/"+clip.State+"/"+frame+" got "+puppet.CurrentFrame);
                        graphic.Sample(clip.State,frame,.7f);
                        using(var vh=new VertexHelper())
                        {
                            typeof(ZatodAtlasGraphic).GetMethods(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Single(m=>m.Name=="OnPopulateMesh" && m.GetParameters()[0].ParameterType==typeof(VertexHelper)).Invoke(graphic,new object[]{vh});
                            if(vh.currentVertCount!=puppet.QuadCount*4 || vh.currentIndexCount!=puppet.QuadCount*6)throw new Exception("Canvas parts differ from world");
                        }
                    }
                    sprite.Sample(clip.State,-1,false,.7f);if(sprite.SampleSeconds!=0)throw new Exception("Negative clock mismatch");
                    sprite.Sample(clip.State,clip.DurationSeconds*3.25f,true,1);
                    float expectedTime=clip.Loop?Mathf.Repeat(clip.DurationSeconds*3.25f,clip.DurationSeconds):clip.DurationSeconds-.0001f;
                    if(Math.Abs(sprite.SampleSeconds-expectedTime)>.00001)throw new Exception("Loop/hold mismatch");
                    actionCount++;
                }
                sprite.Sample(set.Clips[0].State,0,true,1);sprite.StretchWidth(240);
                if(Math.Abs(sprite.Bounds.size.x-2.4f)>.001f)throw new Exception("Chain stretch mismatch");
                sprite.ResetForReuse();sprite.Sample(set.Clips[0].State,0,true,1);
                if(!go.GetComponentInChildren<ZatodAtlasPuppet>().Renderer.enabled)throw new Exception("Pool reacquire failed");
                frameCount+=localFrames;maxQuads=Math.Max(maxQuads,localQuads);
                rows.Add(new{Resource=Path.GetFileName(Path.GetDirectoryName(path)),Actions=set.Clips.Count,Frames=localFrames,MaxQuads=localQuads,TextureBytes=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(geometry.Texture)});
            }
            finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(ui);}
        }
        var roots=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") && p.Contains("/Resources/") && !AssetDatabase.IsValidFolder(p)).Concat(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path)).ToArray();
        var dependencies=AssetDatabase.GetDependencies(roots,true);
        var old=dependencies.Where(p=>p.StartsWith("Assets/Zatod/Art/Imported/") || p.StartsWith("Assets/Zatod/Art/LegacyBaked/")).ToArray();
        var proof=new{ProjectRoot=Directory.GetCurrentDirectory(),NoLegacyDependencies=old.Length==0,BuildRoots=roots.Length,LegacyDependencies=old};
        File.WriteAllText(output+"/archive-proof.json",Newtonsoft.Json.JsonConvert.SerializeObject(proof,Newtonsoft.Json.Formatting.Indented));
        if(old.Length!=0)throw new Exception("Legacy dependencies remain; see archive-proof.json");
        if(sets.Length==0 || actionCount==0 || frameCount==0)throw new Exception("No animation coverage");
        var result=new{Passed=true,Resources=sets.Length,Actions=actionCount,Frames=frameCount,MaxQuads=maxQuads,LegacyDependencies=old,Rows=rows};
        File.WriteAllText(output+"/geometry-verification.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return new{Passed=true,Resources=sets.Length,Actions=actionCount,Frames=frameCount,MaxQuads=maxQuads};
    }
}
