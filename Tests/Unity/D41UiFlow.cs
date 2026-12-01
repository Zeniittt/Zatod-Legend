using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Zatod.Networking;
using Zatod.Presentation;
public static class D41UiFlow
{
    public static async Task<object> Run()
    {
        const BindingFlags all=BindingFlags.Instance|BindingFlags.NonPublic;
        var c=UnityEngine.Object.FindAnyObjectByType<ZatodConnection>();var host=c.GetComponent<ZatodPrototypeView>();
        var ui=(ZatodSummonView)typeof(ZatodPrototypeView).GetField("summonView",all).GetValue(host);int checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        async Task Until(Func<bool> f,string why){float end=Time.realtimeSinceStartup+20;while(!f()){if(Time.realtimeSinceStartup>end)throw new TimeoutException(why+": "+c.Status);await Task.Delay(25);}}
        async Task Logout(){c.Disconnect();await Until(()=>!NetworkClient.active,"logout");await Task.Delay(150);}
        long total=c.Snapshot.Account.NormalSummon.TotalSummons;string id=c.Snapshot.Account.CharacterId;
        string shown=ui.LastShownOperation;
        ui.Roll(1);ui.SelectTab(4);await Until(()=>c.Snapshot.Account.NormalSummon.TotalSummons==total+1,"late reply");
        Check(ui.SelectedTab==4&&!ui.CommonVisible&&!ui.HasModal&&ui.LastShownOperation==shown,"Common late reply leaked into placeholder");
        ui.SelectTab(0);Check(!ui.HasModal,"Return to normal must not replay result");
        Check(!ui.CommonContent.Find("Notice").GetComponent<TMPro.TextMeshProUGUI>().text.Contains("Recruiting"),"Completed late reply left a busy notice");
        await Logout();c.Register("D41_"+Guid.NewGuid().ToString("N").Substring(0,12),"fixture only","127.0.0.1");await Until(()=>c.Snapshot!=null&&c.WorldSelf!=null,"second account");
        host.OpenSummon();Check(c.Snapshot.Account.CharacterId!=id&&c.Snapshot.Account.NormalSummon.TotalSummons==0,"Account isolation");
        Check(ui.LastShownOperation==null&&!ui.HasModal,"Previous account result leaked");
        await Logout();c.Login("D41_Fixture","fixture only","127.0.0.1");await Until(()=>c.Snapshot!=null&&c.WorldSelf!=null,"original account");host.OpenSummon();
        Check(c.Snapshot.Account.CharacterId==id&&c.Snapshot.Account.NormalSummon.TotalSummons==total+1,"Original account changed");
        await Task.Delay(100);Canvas.ForceUpdateCanvases();
        var raycaster=ui.GetComponentInParent<GraphicRaycaster>();
        foreach(string name in new[]{"Tab0","Tab1","Tab2","Tab3","Tab4","Back","BuyTickets"})
        {
            var target=(RectTransform)ui.Board.Find(name);var hits=new List<RaycastResult>();
            var position=RectTransformUtility.WorldToScreenPoint(null,target.TransformPoint(target.rect.center));
            raycaster.Raycast(new PointerEventData(EventSystem.current){position=position},hits);
            Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==target.GetComponent<Button>(),"Blocked click: "+name);
        }
        return new{State="PASS",Checks=checks,LateReply=true,AccountSwitch=true,Raycast=true};
    }
}
