using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zatod.Presentation;
public static class D41Layout
{
    const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    public static async Task<object> Run(int width,int height)
    {
        var editor=typeof(Editor).Assembly;var type=editor.GetType("UnityEditor.GameView");var game=EditorWindow.GetWindow(type);
        var sizes=editor.GetType("UnityEditor.GameViewSizes");var singleton=sizes.BaseType.GetProperty("instance",All).GetValue(null);
        var group=sizes.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(editor.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
        var size=Activator.CreateInstance(editor.GetType("UnityEditor.GameViewSize"),All,null,new object[]{Enum.Parse(editor.GetType("UnityEditor.GameViewSizeType"),"FixedResolution"),width,height,"D41 verification"},null);
        int index=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
        type.GetProperty("selectedSizeIndex",All).SetValue(game,index);game.Repaint();
        double end=EditorApplication.timeSinceStartup+8;while(Screen.width!=width||Screen.height!=height){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException("GameView size");await Task.Delay(30);}
        await Task.Delay(200);Canvas.ForceUpdateCanvases();var ui=UnityEngine.Object.FindAnyObjectByType<ZatodSummonView>();
        var safe=ui.GetComponentInParent<ZatodSafeAreaRoot>();var rect=(RectTransform)safe.transform;var points=new Vector3[4];int checks=0;
        foreach(var button in ui.Board.GetComponentsInChildren<Button>())
        { ((RectTransform)button.transform).GetWorldCorners(points);foreach(var point in points){var p=rect.InverseTransformPoint(point);if(!rect.rect.Contains(new Vector2(p.x,p.y)))throw new Exception("Outside safe area: "+button.name);checks++;} }
        return new{Screen=new[]{Screen.width,Screen.height},Checks=checks,PortalFrame=ui.PortalFrame};
    }
    public static async Task<object> Suite(string output)
    {
        Directory.CreateDirectory(output);var profiles=new[]{new[]{1792,828},new[]{1600,900},new[]{2436,1125},new[]{1600,1200}};
        var results=new System.Collections.Generic.List<object>();
        var ui=UnityEngine.Object.FindAnyObjectByType<ZatodSummonView>();
        foreach(var p in profiles)
        {
            results.Add(await Run(p[0],p[1]));
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"normal-"+p[0]+"x"+p[1]+".png"));await Task.Delay(250);
        }
        await Run(2436,1125);
        var safe=ui.GetComponentInParent<ZatodSafeAreaRoot>();var rect=(RectTransform)safe.transform;safe.enabled=false;
        try
        {
            var area=ZatodSafeAreaRoot.Normalized(new Rect(132,63,2172,1062),2436,1125);rect.anchorMin=area.min;rect.anchorMax=area.max;await Task.Delay(150);Canvas.ForceUpdateCanvases();
            var corners=new Vector3[4];ui.Board.GetWorldCorners(corners);
            foreach(var p in corners){var v=rect.InverseTransformPoint(p);if(v.x<rect.rect.xMin-1||v.x>rect.rect.xMax+1||v.y<rect.rect.yMin-1||v.y>rect.rect.yMax+1)throw new Exception("Board exceeds safe area");}
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"safe-area.png"));await Task.Delay(250);
        }
        finally{safe.enabled=true;}
        await Run(1792,828);ui.OpenWishlist();await Task.Delay(100);ScreenCapture.CaptureScreenshot(Path.Combine(output,"wishlist.png"));await Task.Delay(250);ui.CloseModal();
        ui.OpenHistory();await Task.Delay(100);ScreenCapture.CaptureScreenshot(Path.Combine(output,"history.png"));await Task.Delay(250);ui.CloseModal();
        ui.SelectTab(2);ScreenCapture.CaptureScreenshot(Path.Combine(output,"placeholder.png"));await Task.Delay(250);ui.SelectTab(0);
        var result=new{State="PASS",Profiles=results,SafeArea=true};File.WriteAllText(Path.Combine(output,"layout.json"),Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return result;
    }
    public static string Cleanup()
    {
        var editor=typeof(Editor).Assembly;var type=editor.GetType("UnityEditor.GameView");var game=EditorWindow.GetWindow(type);type.GetProperty("selectedSizeIndex",All).SetValue(game,0);
        var sizes=editor.GetType("UnityEditor.GameViewSizes");var singleton=sizes.BaseType.GetProperty("instance",All).GetValue(null);
        var group=sizes.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(editor.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
        var gt=group.GetType();int built=(int)gt.GetMethod("GetBuiltinCount").Invoke(group,null),count=(int)gt.GetMethod("GetTotalCount").Invoke(group,null);
        for(int i=count-1;i>=built;i--){var size=gt.GetMethod("GetGameViewSize").Invoke(group,new object[]{i});if((string)size.GetType().GetProperty("baseText",All).GetValue(size)=="D41 verification")gt.GetMethod("RemoveCustomSize").Invoke(group,new object[]{i});}
        return "D41 GameView sizes removed";
    }
}
