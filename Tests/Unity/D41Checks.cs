// Editor-only in-memory harness. All player data is confined to Artifacts/D41Checks.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Mirror;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Zatod.Combat;
using Zatod.Heroes;
using Zatod.Networking;
using Zatod.Presentation;

public static class D41Checks
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static T Field<T>(object o, string n) => (T)o.GetType().GetField(n, All).GetValue(o);
    static object Call(object o, string n, params object[] args) => o.GetType().GetMethod(n, All).Invoke(o, args);
    public static string Arm(string output)
    {
        output = Path.GetFullPath(output);
        if (!EditorApplication.isPlaying || NetworkClient.active || NetworkServer.active ||
            !output.StartsWith(Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/D41Checks")) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Requires disconnected Zatod Play Mode and a fresh D41Checks child directory.");
        if (Directory.Exists(output)) throw new Exception("Use a fresh fixture directory.");
        Directory.CreateDirectory(output); Run(output); return output;
    }
    static async void Run(string output)
    {
        checks = 0; string phase = "initialize";
        var c = UnityEngine.Object.FindAnyObjectByType<ZatodConnection>();
        var t = c.GetComponent<TelepathyTransport>(); var view = c.GetComponent<ZatodPrototypeView>();
        string oldProfile = c.DevelopmentProfile; ushort oldPort = c.Port, oldTransport = t.port;
        EditorApplication.CallbackFunction pump = null;
        string server = Path.Combine(output, "Server"), players = Path.Combine(server, "Players"), file = Path.Combine(players, "datas.json");
        Dictionary<int, ZatodPlayerSession> Sessions() => Field<Dictionary<int, ZatodPlayerSession>>(c, "sessions");
        ZatodPlayerSession Session() => Sessions().Values.Single();
        void Start() => Call(c, "InitializeServer", server, players);
        void Push() => Call(c, "SendAccount", NetworkServer.connections.Single().Value, Session(), false);
        async Task Until(Func<bool> f, string why, double timeout = 25)
        { double end = EditorApplication.timeSinceStartup + timeout; while (!f()) { if (EditorApplication.timeSinceStartup > end) throw new TimeoutException(why + ": " + c.Status); await Task.Delay(25); } }
        void Report(string state, object detail) => File.WriteAllText(Path.Combine(output, "unity.json"), Newtonsoft.Json.JsonConvert.SerializeObject(new { State = state, Checks = checks, Phase = phase, Detail = detail }, Newtonsoft.Json.Formatting.Indented));
        async Task Logout() { c.Disconnect(); await Until(() => !NetworkClient.active && Sessions().Count == 0, "logout"); }
        async Task Login() { c.Login("D41_Fixture", "fixture only", "127.0.0.1"); await Until(() => c.Snapshot != null && c.WorldSelf != null, "login"); }
        async Task Roll(int count)
        { long before = c.Snapshot.Account.NormalSummon.TotalSummons; c.SummonRoll(count); await Until(() => !c.ItemOperationBusy && c.Snapshot.Account.NormalSummon.TotalSummons == before + count, "roll " + count); }
        try
        {
            Report("RUNNING", null);
            c.DevelopmentProfile = "d41-" + Guid.NewGuid().ToString("N"); c.Port = t.port = 17941; Start();
            pump = () => { if (NetworkServer.active) { Call(c, "UpdateWorldServer"); Call(c, "UpdateEconomyServer"); Call(c, "UpdateRooms"); } };
            EditorApplication.update += pump;
            c.Register("D41_Fixture", "fixture only", "127.0.0.1"); await Until(() => c.Snapshot != null && c.WorldSelf != null, "register");
            string id = c.Snapshot.Account.CharacterId;
            Check(CurrencyBalance.GetDiamond(c.Snapshot.Account) == 0 && c.Snapshot.Account.NormalSummon.TotalSummons == 0, "New player grant/migration");
            var originalHeroes = c.Snapshot.Account.HeroDesk.Select(x => x.HeroInstanceId).ToArray();
            long gold = CurrencyBalance.GetGold(c.Snapshot.Account);
            CurrencyBalance.AddDiamond(Session().Account, 100000); Call(c, "SaveOwned", Session()); Push();
            await Until(() => CurrencyBalance.GetDiamond(c.Snapshot.Account) == 100000, "fixture funding");
            view.OpenSummon(); var ui = Field<ZatodSummonView>(view, "summonView");
            int frame = Time.frameCount, portal = ui.PortalFrame; await Task.Delay(220);
            Check(Time.frameCount > frame && ui.PortalFrame != portal, "Portal must advance on real PlayerLoop");
            phase = "five tabs"; long rev = c.Snapshot.Account.Revision;
            for (int i = 1; i < 5; i++)
            { ui.Board.Find("Tab" + i).GetComponent<Button>().onClick.Invoke(); Check(ui.SelectedTab == i && !ui.CommonVisible && !ui.HasModal, "Placeholder tab " + i); ui.Roll(10); }
            await Task.Delay(150); Check(c.Snapshot.Account.Revision == rev, "Placeholder tab spent resources");
            ui.SelectTab(0); ui.OpenWishlist(); Check(!ui.HasModal, "Wishlist must stay locked below 50");
            phase = "buy and UI draws";
            ui.OpenPurchase(10); ui.Board.Find("Modal/Panel/Buy").GetComponent<Button>().onClick.Invoke();
            await Until(() => !c.ItemOperationBusy && c.Snapshot.Account.Inventory.Count(x => x.ItemId == "summon_ticket") == 10, "UI buy");
            Check(CurrencyBalance.GetDiamond(c.Snapshot.Account) == 98000 && CurrencyBalance.GetGold(c.Snapshot.Account) == gold, "Ticket price/Gold isolation");
            ui.CommonContent.Find("RecruitTen").GetComponent<Button>().onClick.Invoke();
            await Until(() => c.Snapshot.Account.NormalSummon.TotalSummons == 10 && ui.LastShownOperation != null, "UI x10");
            string firstOp = ui.LastShownOperation; var first = c.Snapshot.Account.NormalSummon.Operations.Single(x => x.OperationId == firstOp);
            Check(first.Results.Count == 10 && first.Results.Any(x => x.HeroCard) && first.Results.Any(x => x.HeroCard && c.ClientSummonCatalog.Data.FirstTenHeroes.Contains(x.HeroDefinitionId)), "First10 receipt");
            ui.CommonContent.Find("SkipAnimation").GetComponent<Button>().onClick.Invoke();
            Check(ui.HasModal && ui.Board.Find("Modal/Panel/Result9") != null, "Ten result cards"); ui.CloseModal();
            c.BuySummonTickets(100); await Until(() => !c.ItemOperationBusy && c.Snapshot.Account.Inventory.Count(x => x.ItemId == "summon_ticket") == 100, "Buy100");
            ui.Roll(1); await Until(() => c.Snapshot.Account.NormalSummon.TotalSummons == 11, "UI x1"); ui.SelectTab(1); ui.SelectTab(0);
            Check(c.Snapshot.Account.NormalSummon.TenDrawCount == 1, "0-10 reset cycle");
            for (int i = 0; i < 5; i++) await Roll(10);
            phase = "wishlist"; ui.OpenWishlist(); Check(ui.HasModal, "Unlocked wishlist");
            ui.Board.Find("Modal/Panel/HeroPool/Viewport/Content/Hero_razor")?.GetComponent<Button>().onClick.Invoke();
            var choices = c.ClientSummonCatalog.Data.Heroes.Where(x => c.ClientCatalog.Hero(x.HeroId).InitialStars == 3).Select(x => x.HeroId).Take(2).ToArray();
            ui.CloseModal(); c.SaveSummonWishes(choices); await Until(() => !c.ItemOperationBusy && c.Snapshot.Account.NormalSummon.WishSlots[0].HeroDefinitionId == choices[0], "Save wishlist");
            Check(c.Snapshot.Account.NormalSummon.WishSlots[1].HeroDefinitionId == choices[1], "Wishlist roundtrip");
            phase = "old receipt retry outside history";
            new ItemInventory(Session().Account, c.ClientCatalog).AddItemByItemId("summon_ticket", 300); Call(c, "SaveOwned", Session()); Push();
            await Until(() => c.Snapshot.Account.Inventory.Count(x => x.ItemId == "summon_ticket") >= 300, "fixture tickets");
            for (int i = 0; i < 22; i++) await Roll(10);
            Check(!c.Snapshot.Account.NormalSummon.Operations.Any(x => x.OperationId == firstOp), "History must be bounded");
            rev = c.Snapshot.Account.Revision; long total = c.Snapshot.Account.NormalSummon.TotalSummons;
            c.Request(new ZatodRequest { Command = "summon_roll", Number = 10, B = c.ClientSummonCatalog.Key, OperationId = firstOp });
            await Until(() => c.Snapshot.Account.NormalSummon.Operations.Any(x => x.OperationId == firstOp), "Return old durable receipt");
            Check(c.Snapshot.Account.Revision == rev && c.Snapshot.Account.NormalSummon.TotalSummons == total, "Retry duplicated rewards/cost");
            phase = "restart"; var owned = Session().Account.HeroDesk.Select(x => x.HeroInstanceId).ToArray();
            Check(originalHeroes.All(owned.Contains), "Summon replaced existing Hero identity");
            await Logout(); NetworkServer.Shutdown(); await Task.Delay(100); Start(); await Login();
            Check(c.Snapshot.Account.CharacterId == id && c.Snapshot.Account.NormalSummon.TotalSummons == total && c.Snapshot.Account.HeroDesk.Select(x => x.HeroInstanceId).SequenceEqual(owned), "Restart lost results/GUIDs");
            rev = c.Snapshot.Account.Revision;
            c.Request(new ZatodRequest { Command = "summon_roll", Number = 10, B = c.ClientSummonCatalog.Key, OperationId = firstOp });
            await Until(() => c.Snapshot.Account.NormalSummon.Operations.Any(x => x.OperationId == firstOp), "Retry after restart");
            Check(c.Snapshot.Account.Revision == rev, "Restart retry changed revision");
            phase = "lost reply and reconnect";
            long beforeLost = c.Snapshot.Account.NormalSummon.TotalSummons;
            c.SummonRoll(10);
            var pending = Field<ZatodRequest>(c, "pendingItemOperation");
            // Commit the exact in-flight request, then disconnect before a reply can arrive.
            Session().SummonOperation(c.ClientSummonCatalog, pending.Command, pending.Number, pending.Heroes, pending.B, pending.OperationId, () => Call(c, "SaveOwned", Session()));
            await Logout(); await Login();
            await Until(() => !c.ItemOperationBusy && c.Snapshot.Account.NormalSummon.TotalSummons == beforeLost + 10, "Lost reply reconciliation");
            Check(c.Snapshot.Account.NormalSummon.Operations.Any(x => x.OperationId == pending.OperationId), "Lost reply receipt missing");
            total = beforeLost + 10;
            phase = "PvP guard";
            long diamondsBeforeQueue = CurrencyBalance.GetDiamond(c.Snapshot.Account);
            c.FindPvp(c.Snapshot.FreePvpHeroIds.Take(5)); await Until(() => c.Status.Contains("Finding a second"), "Queue fixture");
            c.BuySummonTickets(1); await Until(() => c.Status.StartsWith("Error:") && !c.ItemOperationBusy, "PvP purchase guard");
            Check(CurrencyBalance.GetDiamond(c.Snapshot.Account) == diamondsBeforeQueue, "Queued PvP purchase spent Diamonds");
            c.Cancel(); await Until(() => !c.FindingPvp && c.Status.StartsWith("Connected"), "Cancel queue");
            phase = "persist rejection";
            string beforeDisk = File.ReadAllText(file);
            File.Move(file, file + ".held"); Directory.CreateDirectory(file);
            try
            {
                c.SummonRoll(1); await Until(() => c.Status.StartsWith("Error:") && !c.ItemOperationBusy, "Persist rejection");
                Check(Session().Account.NormalSummon.TotalSummons == total, "Persist failure changed server draws");
            }
            finally { Directory.Delete(file); File.Move(file + ".held", file); }
            Check(File.ReadAllText(file) == beforeDisk, "Failed transaction changed committed database");
            await Roll(1); total++;
            phase = "capture ready"; view.OpenSummon(); ui.Refresh(c.Snapshot.Account);
            Report("READY", new { Total = total, Database = file, Frame = Time.frameCount, FirstOperation = firstOp });
            await Until(() => File.Exists(Path.Combine(output, "finish")), "capture release", 900);
            Report("PASS", new { Total = total, Restart = true, OldReceiptRetry = true, Database = file });
        }
        catch (Exception e) { Report("FAIL", e.ToString()); }
        finally
        {
            c.Disconnect(); if (pump != null) EditorApplication.update -= pump; NetworkServer.Shutdown();
            PlayerPrefs.DeleteKey("Zatod.Username." + c.DevelopmentProfile); PlayerPrefs.DeleteKey("ZatodPrototype.Server." + c.DevelopmentProfile); PlayerPrefs.Save();
            c.DevelopmentProfile = oldProfile; c.Port = oldPort; t.port = oldTransport;
        }
    }
}

