using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Zatod.Animation;
using Zatod.Combat;
using Zatod.Heroes;
using Zatod.Presentation;

public static class ZatodAtlasPlayChecks
{
    public static async Task<object> Run(string report)
    {
        if(!Application.isPlaying || !Application.dataPath.Contains("/Artifacts/"))throw new InvalidOperationException("Use isolated Play Mode.");
        int startFrame=Time.frameCount;await Task.Delay(200);if(Time.frameCount<=startFrame)throw new Exception("Player loop stalled");
        var root=new GameObject("Atlas play verification");
        var canvasRoot=new GameObject("Atlas Canvas verification",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        canvasRoot.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var catalog=HeroDataJson.LoadBundledCatalog();var results=new List<object>();
        int draws=0,uiHeroes=0,hudEffects=0,worldActors=0;
        var seen=new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var ids=catalog.FreePvp.HeroIds.ToArray();
            for(int batch=0;batch<ids.Length;batch+=5)
            {
                var left=ids.Skip(batch).Take(5).Select(catalog.FreePvp.CreatePreset).ToArray();
                var right=Enumerable.Range(0,left.Length).Select(i=>catalog.FreePvp.CreatePreset(ids[(batch+5+i)%ids.Length])).ToArray();
                var match=ZatodMatchFactory.Versus(catalog,left,right,(uint)(912345+batch),"atlas-batch-"+batch,false);
                foreach(var actor in match.Players.Concat(match.Waves.SelectMany(w=>w.Enemies)))actor.InitialEnergy=1000;
                using(var assets=ZatodBattleAssets.Prepare(match))
                {
                    var go=new GameObject("Battle stage");go.transform.SetParent(root.transform,false);var stage=go.AddComponent<ZatodBattleStage>();
                    var sim=new ZatodBattleSimulation(match);int ticks=0,maxEffects=0;
                    while(!sim.Finished && ticks<1600)
                    {
                        var frame=sim.Frame();ulong before=frame.Digest;
                        stage.Draw(frame,sim,.04,0,true,false);draws++;
                        if(sim.Frame().Digest!=before)throw new Exception("Presentation mutated combat state");
                        foreach(var sprite in go.GetComponentsInChildren<ZatodBattleSprite>())
                        {
                            if(!sprite.UsesAtlas || !sprite.HasSample)throw new Exception("Missing native sample: "+sprite.Resource);
                            seen.Add(sprite.Resource);
                        }
                        maxEffects=Math.Max(maxEffects,stage.EffectCount);sim.Step();ticks++;
                    }
                    if(!sim.Finished)throw new Exception("Battle exceeded expected tick budget");
                    stage.Draw(sim.Frame(),sim,0,0,false,false);
                    var replay=new ZatodBattleSimulation(match).RunToCompletion();
                    if(replay.Digest!=sim.Replay().Digest || replay.Winner!=sim.Replay().Winner)throw new Exception("Replay/checker digest differs");
                    // Reverse seek reconstructs core then samples the same presentation clock.
                    var rewind=new ZatodBattleSimulation(match);for(int i=0;i<20 && !rewind.Finished;i++)rewind.Step();
                    stage.Draw(rewind.Frame(),rewind,0,0,false,false);
                    var poses=go.GetComponentsInChildren<ZatodBattleSprite>().Select(s=>(s.Resource,s.CurrentState,s.SampleFrame)).ToArray();
                    stage.Draw(rewind.Frame(),rewind,0,0,false,false);
                    if(!poses.SequenceEqual(go.GetComponentsInChildren<ZatodBattleSprite>().Select(s=>(s.Resource,s.CurrentState,s.SampleFrame))))throw new Exception("Paused replay pose changed");
                    results.Add(new{Batch=batch,Players=left.Length+right.Length,Ticks=ticks,MaxEffects=maxEffects,Digest=replay.Digest,PreparedAssets=assets.Count});
                    stage.Clear();if(stage.Pool.ActiveCount!=0)throw new Exception("Effect leases retained after clear");
                    UnityEngine.Object.DestroyImmediate(go);
                }
                await Task.Yield();
            }
            var campaign=CampaignDataJson.Load(catalog);var account=campaign.CreateDemoCharacter(catalog);
            account.HeroDesk=catalog.Data.Heroes.Select(h=>catalog.CreateHero(h.Id,Guid.NewGuid().ToString())).ToList();
            var detailGo=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Zatod/UI/Hero/ZatodHeroDetailView"),canvasRoot.transform,false);
            var detail=detailGo.GetComponent<ZatodHeroDetailView>();detail.Configure(null);
            foreach(var hero in account.HeroDesk)
            {
                detail.Open(catalog,account,hero.HeroInstanceId,()=>{});Canvas.ForceUpdateCanvases();await Task.Yield();
                var idle=detail.GetComponentsInChildren<ZatodAtlasGraphic>().FirstOrDefault(g=>g.QuadCount>0);
                if(idle==null || idle.mainTexture==null)throw new Exception("Hero detail atlas missing: "+hero.HeroDefinitionId);
                detail.SelectTab(true);Canvas.ForceUpdateCanvases();await Task.Yield();
                if(!detail.GetComponentsInChildren<ZatodAtlasGraphic>().Any(g=>g.QuadCount>0))throw new Exception("Hero skill portrait atlas missing");
                detail.SelectTab(false);uiHeroes++;
                var definition=catalog.Hero(hero.HeroDefinitionId);
                if(!string.IsNullOrEmpty(definition.BodyPrefabResource))
                {
                    var body=UnityEngine.Object.Instantiate(Resources.Load<GameObject>(definition.BodyPrefabResource));
                    if(!body.GetComponent<ZatodBattleSprite>().UsesAtlas)throw new Exception("Body prefab retained baked renderer");
                    UnityEngine.Object.DestroyImmediate(body);
                }
            }
            UnityEngine.Object.DestroyImmediate(detailGo);
            foreach(var path in Directory.GetFiles("Assets/Zatod/Resources/Zatod","AnimationSet.txt",SearchOption.AllDirectories))
            {
                string resource=Path.GetFileName(Path.GetDirectoryName(path));
                if(resource.StartsWith("eff_",StringComparison.Ordinal))
                {
                    var effect=ZatodHudEffect.Create(canvasRoot.transform,resource,Vector2.zero,300);
                    effect.Draw(effect.Duration*.4,true,false);Canvas.ForceUpdateCanvases();
                    var graphic=effect.GetComponent<ZatodAtlasGraphic>();
                    if(graphic==null || !graphic.enabled || graphic.CurrentFrame<0)throw new Exception("HUD atlas missing: "+resource);
                    int frame=graphic.CurrentFrame;effect.Draw(effect.Duration*.4,true,false);if(frame!=graphic.CurrentFrame)throw new Exception("Paused HUD advanced");
                    effect.Draw(effect.Duration*1.4,true,true);effect.Draw(-1,true,false);if(graphic.enabled)throw new Exception("HUD negative elapsed remained visible");
                    UnityEngine.Object.DestroyImmediate(effect.gameObject);hudEffects++;
                }
                if(new[]{"eff_UI_Main_Pve","eff_UI_Main_Pvp","eff_UI_Main_Guild","eff_UI_Main_fancytower","eff_UI_Main_Pvp_fort"}.Contains(resource))
                {
                    var world=new GameObject("World idle check");world.AddComponent<ZatodWorldIdleVisual>().Initialize("Zatod/"+resource+"/AnimationSet",3);
                    var visual=world.GetComponent<ZatodBattleSprite>();float before=visual.SampleSeconds;await Task.Delay(50);
                    if(!visual.HasSample || visual.SampleSeconds==before || visual.Bounds.size.y<=0)throw new Exception("World atlas did not animate");
                    UnityEngine.Object.DestroyImmediate(world);worldActors++;
                }
            }
            var result=new{Passed=true,Battles=results.Count,DrawnFrames=draws,ResourcesObservedInBattle=seen.Count,HeroDetailAndSkillViews=uiHeroes,HudEffects=hudEffects,WorldBuildings=worldActors,
                FramesAdvanced=Time.frameCount-startFrame,MemoryOnly=true,BattleResults=results};
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report)));File.WriteAllText(report,Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return result;
        }
        finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(canvasRoot);}
    }
}
