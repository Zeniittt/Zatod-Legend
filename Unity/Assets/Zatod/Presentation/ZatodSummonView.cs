using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zatod.Heroes;
using Zatod.Networking;
using static Zatod.Presentation.ZatodHeroUi;

namespace Zatod.Presentation
{
    public sealed class ZatodSummonView : MonoBehaviour
    {
        public const string ArtPath = "Zatod/UI/Summon/Native/";
        public RectTransform Board, CommonContent;
        public TMP_FontAsset Font;
        public int SelectedTab { get; private set; }
        public bool CommonVisible => CommonContent.gameObject.activeSelf;
        public bool HasModal => modal != null;
        public string LastShownOperation { get; private set; }
        public int PortalFrame => portal.CurrentFrame;
        HeroCatalog heroes; SummonCatalog summons; CharacterData account; ZatodConnection client;
        TextMeshProUGUI diamonds, tickets, pity, progress, notice;
        RectTransform wishCards, modal;
        Button once, ten, retry;
        readonly List<Button> tabs = new List<Button>();
        readonly string[] tabKeys = { "summon/tab_summon", "summon/tab_destiny", "summon/tab_timely", "summon/tab_beginner", "summonrisestar/risestar_icon" };
        readonly string[] names = { "Common Portal", "Destiny Portal", "Time-Limited Portal", "Beginner Portal", "Star Portal" };
        ZatodSummonVisual portal, burst;
        string pendingViewOperation, accountId;
        SummonReceipt animating;
        double animationStarted, requestStarted;
        Action close;
        static Sprite Native(string resource) => Resources.Load<Sprite>(ArtPath + resource) ?? ZatodInventoryView.Native(resource.Replace("UI/alpha/1080P/", ""));
        static string Ui(string path) => "UI/alpha/1080P/" + path;
        public static Image Pic(Transform parent, string name, string art, float x, float y, float w, float h, bool hit = false)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = Native(Ui(art)); image.raycastTarget = hit; return image;
        }
        TextMeshProUGUI Label(Transform p, string name, string text, float x, float y, float w, float h, int size = 27)
        {
            var t = Text(p, name, text, Font, size); Place(t.rectTransform, x, y, w, h);
            t.alignment = TextAlignmentOptions.Center; t.color = new Color(1, .94f, .71f);
            t.outlineWidth = .16f; t.outlineColor = new Color(.18f, .1f, .05f); return t;
        }
        Button NativeButton(Transform p, string name, string text, float x, float y, float w, float h, Action action, string art = "common/button_a_butt")
        {
            var image = Pic(p, name, art, x, y, w, h, true); var b = image.gameObject.AddComponent<Button>(); b.targetGraphic = image;
            b.onClick.AddListener(() => { try { action(); } catch (Exception e) { notice.text = e.Message; } });
            Caption(b, text, Font, 27); return b;
        }
        public static ZatodSummonView Create(Transform parent, TMP_FontAsset font)
        {
            var root = Box(parent, "ZatodSummonView"); Stretch(root);
            var v = root.gameObject.AddComponent<ZatodSummonView>();
            v.Font = Resources.Load<TMP_FontAsset>("Zatod/UI/Inventory/Fonts/InventoryRegular") ?? font;
            var bg = Pic(root, "Background", "bg/summon_bg", 0, 0, 1792, 828, true); Stretch(bg.rectTransform);
            v.Board = Box(root, "SummonBoard", w: 1792, h: 828);
            var fit = v.Board.gameObject.AddComponent<ZatodResponsiveLayout>(); fit.DesignSize = new Vector2(1792, 828); fit.Fit();
            v.CommonContent = Box(v.Board, "CommonContent", w: 1792, h: 828);
            v.portal = v.Visual(v.CommonContent, "Portal", "eff_UI_SummonCircle_OpenCard", 896, 430, 3800, true);
            v.portal.Play("Loop", true);
            Pic(v.CommonContent, "CommonTitle", "summon/title", 560, 8, 675, 258);
            var pityShade = Box(v.CommonContent, "PityBackdrop", 460, 374, 850, 55).gameObject.AddComponent<Image>();
            pityShade.color = new Color(.08f, .03f, .02f, .28f); pityShade.raycastTarget = false;
            v.pity = v.Label(v.CommonContent, "ThreeStarPity", "", 460, 368, 850, 66, 36); v.pity.fontStyle = FontStyles.Bold;
            v.progress = v.Label(v.CommonContent, "HeroPity", "", 600, 432, 580, 36, 22);
            v.Label(v.CommonContent, "WishLabel", "Wishlist", 600, 511, 150, 45, 29);
            v.wishCards = Box(v.CommonContent, "WishCards", 748, 467, 278, 128);
            v.NativeButton(v.CommonContent, "EditWishlist", "", 1070, 495, 70, 70, v.OpenWishlist, "summon/transform_btn");
            Pic(v.CommonContent.Find("EditWishlist"), "Arrows", "summon/transform", 17, 17, 36, 36);
            Pic(v.CommonContent, "OnceTicket", "icon/soulchest_ticket", 650, 650, 30, 38); v.Label(v.CommonContent, "OnceCost", "x1", 685, 654, 65, 34, 23);
            Pic(v.CommonContent, "TenTicket", "icon/soulchest_ticket", 1065, 650, 30, 38); v.Label(v.CommonContent, "TenCost", "x10", 1100, 654, 65, 34, 23);
            v.once = v.NativeButton(v.CommonContent, "RecruitOnce", "Recruit", 580, 695, 200, 76, () => v.Roll(1));
            v.ten = v.NativeButton(v.CommonContent, "RecruitTen", "Recruit x10", 995, 695, 200, 76, () => v.Roll(10));
            var history = v.NativeButton(v.CommonContent, "History", "History", 50, 540, 110, 90, v.OpenHistory, "summon/record/summon_record_icon");
            Place(history.GetComponentInChildren<TextMeshProUGUI>().rectTransform, -10, 85, 130, 32);
            var info = v.NativeButton(v.CommonContent, "HeroInfo", "Hero Info", 60, 670, 90, 90, v.OpenRules, "summon/rule_btn");
            Pic(info.transform, "InfoSymbol", "common/rule_butt", 32, 16, 24, 60);
            Place(info.GetComponentInChildren<TextMeshProUGUI>().rectTransform, -20, 85, 130, 32);
            v.NativeButton(v.CommonContent, "Info", "i", 1090, 98, 40, 42, v.OpenRules, "dreamland/rule_butt_bj");
            v.NativeButton(v.Board, "Back", "", 46, 20, 70, 70, () => v.close?.Invoke(), "common/break_butt_bj");
            Pic(v.Board.Find("Back"), "Arrow", "common/break_butt", 17, 15, 38, 42);
            Pic(v.Board, "DiamondIcon", "icon/diamond", 970, 17, 45, 45);
            v.diamonds = v.Label(v.Board, "DiamondBalance", "", 780, 15, 184, 46, 28);
            Pic(v.Board, "TicketIcon", "icon/soulchest_ticket", 1233, 16, 32, 45);
            v.tickets = v.Label(v.Board, "TicketBalance", "", 1060, 15, 160, 46, 28);
            v.NativeButton(v.Board, "BuyTickets", "+", 1285, 15, 48, 48, () => v.OpenPurchase(1));
            for (int i = 0; i < 5; i++)
            {
                int index = i; string art = i == 4 ? "summonrisestar/risestar_icon2" : v.tabKeys[i] + "_unchoose";
                var b = v.NativeButton(v.Board, "Tab" + i, "", 1585, 150 + i * 125, 160, 120, () => v.SelectTab(index), art);
                v.Label(b.transform, "Name", v.names[i], -5, 83, 170, 40, 22); v.tabs.Add(b);
            }
            v.notice = v.Label(v.CommonContent, "Notice", "", 250, 785, 1260, 32, 21);
            v.retry = v.NativeButton(v.CommonContent, "RetryPending", "Retry", 1350, 770, 150, 48, () => v.client?.RetryItemOperation());
            v.retry.gameObject.SetActive(false);
            v.SelectTab(0); root.gameObject.SetActive(false); return v;
        }
        ZatodSummonVisual Visual(Transform parent, string name, string resource, float x, float y, float width, bool sound)
        {
            var r = Box(parent, name); r.anchorMin = r.anchorMax = Vector2.up; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = new Vector2(x, -y);
            var v = r.gameObject.AddComponent<ZatodSummonVisual>(); v.Initialize(resource, width, sound); return v;
        }
        public void Open(HeroCatalog catalog, SummonCatalog config, CharacterData owned, ZatodConnection connection, Action onClose)
        {
            heroes = catalog; summons = config; client = connection; close = onClose;
            if (accountId != owned.CharacterId) { LastShownOperation = null; pendingViewOperation = null; }
            accountId = owned.CharacterId; account = owned; gameObject.SetActive(true); transform.SetAsLastSibling(); SelectTab(0); Refresh(owned);
        }
        public void SelectTab(int index)
        {
            if (index < 0 || index >= 5) throw new ArgumentOutOfRangeException(nameof(index));
            CloseModal(); StopAnimation(); pendingViewOperation = null; SelectedTab = index; CommonContent.gameObject.SetActive(index == 0);
            for (int i = 0; i < tabs.Count; i++) tabs[i].image.sprite = Native(Ui(i == 4 ? "summonrisestar/risestar_icon" + (i == index ? "" : "2") : tabKeys[i] + (i == index ? "_choose" : "_unchoose")));
            if (account != null) Refresh(account);
        }
        public void Refresh(CharacterData owned)
        {
            account = owned; if (owned == null) { gameObject.SetActive(false); return; }
            diamonds.text = CurrencyBalance.GetDiamond(owned).ToString("N0"); tickets.text = owned.Inventory.Count(i => i.ItemId == summons.Data.TicketItemId).ToString("N0");
            var state = owned.NormalSummon ?? new NormalSummonState();
            pity.text = "Guaranteed 3-Star Hero in " + (80 - state.DrawsSinceLastThreeStar) + " draws";
            progress.text = "Hero guarantee  " + state.TenDrawCount + "/10";
            once.interactable = ten.interactable = (client == null || !client.ItemOperationBusy) && animating == null;
            retry.gameObject.SetActive(client != null && client.ItemOperationBusy && Time.unscaledTimeAsDouble - requestStarted > 8);
            if (client != null && !client.ItemOperationBusy && (notice.text == "Recruiting..." || notice.text.StartsWith("Waiting for server.", StringComparison.Ordinal))) notice.text = "";
            DrawWishes();
            if (!string.IsNullOrEmpty(pendingViewOperation))
            {
                var receipt = state.Operations.FirstOrDefault(x => x.OperationId == pendingViewOperation);
                if (receipt != null)
                {
                    pendingViewOperation = null;
                    if (SelectedTab == 0 && gameObject.activeInHierarchy) PlayResult(receipt);
                }
            }
            if (client != null && client.Status.StartsWith("Error:", StringComparison.Ordinal)) notice.text = client.Status;
        }
        void DrawWishes()
        {
            ZatodInventoryView.Clear(wishCards);
            var state = account.NormalSummon; bool unlocked = (state?.TotalSummons ?? 0) >= 50;
            bool sameWeek = state?.WishWeekKey == summons.WeekKey(client?.ServerNow ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            for (int i = 0; i < 2; i++)
            {
                var slot = state?.WishSlots.ElementAtOrDefault(i);
                var card = Pic(wishCards, "Wish" + i, "summon/hero_icon_bg", i * 145, 0, 130, 130);
                if (unlocked && !string.IsNullOrEmpty(slot?.HeroDefinitionId))
                {
                    var image = Pic(card.transform, "Portrait", "summon/unknow_hero_bg", 5, 5, 120, 120);
                    image.sprite = ZatodBattleHudLayout.Portrait(slot.HeroDefinitionId); image.preserveAspect = true;
                    Label(card.transform, "Stars", "3-Star", 4, 98, 122, 27, 20);
                    if (sameWeek && slot.UsedThisWeek) Label(card.transform, "Acquired", "Acquired", 0, 45, 130, 34, 23);
                }
                else Label(card.transform, "Empty", unlocked ? "+" : "50 draws", 0, 45, 130, 38, 23);
            }
        }
        public void Roll(int count)
        {
            if (SelectedTab != 0 || client == null || client.ItemOperationBusy) return;
            if (account.Inventory.Count(i => i.ItemId == summons.Data.TicketItemId) < count) { OpenPurchase(count - account.Inventory.Count(i => i.ItemId == summons.Data.TicketItemId)); return; }
            notice.text = "Recruiting..."; client.SummonRoll(count); pendingViewOperation = client.PendingItemOperationId; requestStarted = Time.unscaledTimeAsDouble;
        }
        void PlayResult(SummonReceipt receipt)
        {
            if (receipt.Command != "summon_roll" || receipt.Results.Count == 0) return;
            StopAnimation(); animating = receipt; LastShownOperation = receipt.OperationId;
            notice.text = "";
            int quality = receipt.Results.Where(x => x.HeroCard).Select(x => x.InitialStars).DefaultIfEmpty(0).Max();
            string color = new[] { "green", "blue", "purple", "gold" }[quality];
            portal.Play("Start_" + color, false);
            burst = Visual(CommonContent, "Opening", "eff_UI_SummonCircle_OpenCard_" + color, 896, 445, 1550, false); burst.Play("Start_" + color, false);
            animationStarted = Time.unscaledTimeAsDouble;
            NativeButton(CommonContent, "SkipAnimation", "Skip", 1370, 715, 130, 52, FinishAnimation);
            once.interactable = ten.interactable = false;
        }
        void Update()
        {
            if (animating != null && Time.unscaledTimeAsDouble - animationStarted >= portal.Duration) FinishAnimation();
            if (client != null && client.ItemOperationBusy && Time.unscaledTimeAsDouble - requestStarted > 8 && SelectedTab == 0)
            {
                notice.text = "Waiting for server. Reconnect or retry the pending request.";
                retry.gameObject.SetActive(true);
            }
        }
        void FinishAnimation() { var result = animating; StopAnimation(); if (result != null && SelectedTab == 0) ShowResults(result); }
        void StopAnimation()
        {
            animating = null;
            var skip = CommonContent?.Find("SkipAnimation"); if (skip != null) { skip.gameObject.SetActive(false); Destroy(skip.gameObject); }
            if (burst != null) { burst.gameObject.SetActive(false); Destroy(burst.gameObject); burst = null; }
            if (portal != null) portal.Play("Loop", true);
            if (once != null) once.interactable = ten.interactable = client == null || !client.ItemOperationBusy;
        }
        void OnDisable() { pendingViewOperation = null; CloseModal(); StopAnimation(); }
        RectTransform Modal(string title)
        {
            CloseModal(); modal = Box(Board, "Modal", w: 1792, h: 828);
            var shade = modal.gameObject.AddComponent<Image>(); shade.color = new Color(0, 0, 0, .78f); shade.raycastTarget = true;
            var backing = Box(modal, "PanelBacking", 270, 75, 1252, 680).gameObject.AddComponent<Image>();
            backing.color = new Color(.12f, .075f, .04f, .97f); backing.raycastTarget = false;
            var panel = Pic(modal, "Panel", "summon/wish_scene_bg", 270, 75, 1252, 680);
            Label(panel.transform, "Title", title, 140, 20, 970, 60, 34);
            NativeButton(panel.transform, "Close", "Close", 1020, 600, 190, 60, CloseModal); return panel.rectTransform;
        }
        public void CloseModal() { if (modal != null) { modal.gameObject.SetActive(false); Destroy(modal.gameObject); modal = null; } }
        public void OpenPurchase(int missing)
        {
            var panel = Modal("Summon Tickets");
            int amount = Math.Clamp(missing, 1, summons.Data.MaxPurchase);
            var value = Label(panel, "PurchaseAmount", "", 300, 210, 650, 120, 38);
            void UpdateText() => value.text = amount + " tickets\n" + checked(amount * summons.Data.TicketDiamondPrice) + " Diamonds";
            NativeButton(panel, "Less", "-", 250, 245, 80, 70, () => { amount = Math.Max(1, amount - 1); UpdateText(); });
            NativeButton(panel, "More", "+", 930, 245, 80, 70, () => { amount = Math.Min(summons.Data.MaxPurchase, amount + 1); UpdateText(); });
            NativeButton(panel, "Buy", "Buy tickets", 500, 430, 250, 80, () => { client?.BuySummonTickets(amount); CloseModal(); }); UpdateText();
        }
        public void OpenWishlist()
        {
            if ((account.NormalSummon?.TotalSummons ?? 0) < 50) { notice.text = "Wishlist unlocks after 50 common draws."; return; }
            var panel = Modal("Wishlist - choose two 3-Star Heroes");
            var state = account.NormalSummon; bool sameWeek = state.WishWeekKey == summons.WeekKey(client?.ServerNow ?? 0);
            var choices = state.WishSlots.Select(x => x.HeroDefinitionId ?? "").ToArray(); int active = 0;
            var labels = new TextMeshProUGUI[2];
            for (int i = 0; i < 2; i++)
            {
                int n = i; var button = NativeButton(panel, "Position" + i, "", 330 + i * 320, 85, 300, 55, () => active = n);
                labels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
            }
            void Titles() { for (int i = 0; i < 2; i++) labels[i].text = (string.IsNullOrEmpty(choices[i]) ? "Choose Hero" : heroes.Hero(choices[i]).Name) + (sameWeek && state.WishSlots[i].UsedThisWeek ? " (Acquired)" : ""); }
            var scroll = Scroll(panel, "HeroPool", out var content); Place((RectTransform)scroll.transform, 65, 165, 1120, 390);
            var entries = summons.Data.Heroes.Select(x => heroes.Hero(x.HeroId)).Where(x => x.InitialStars == 3).ToArray();
            content.sizeDelta = new Vector2(0, Mathf.Ceil(entries.Length / 8f) * 150);
            for (int i = 0; i < entries.Length; i++)
            {
                var hero = entries[i]; int x = i % 8, y = i / 8;
                var b = NativeButton(content, "Hero_" + hero.Id, "", x * 137, y * 150, 125, 135, () =>
                {
                    if (sameWeek && state.WishSlots[active].UsedThisWeek) { notice.text = "This position is acquired until next week."; return; }
                    if (choices[1 - active] == hero.Id) { notice.text = "Choose two different Heroes."; return; }
                    choices[active] = hero.Id; Titles(); active = 1 - active;
                }, "summon/hero_icon_bg");
                var pic = Pic(b.transform, "Portrait", "summon/unknow_hero_bg", 6, 4, 113, 105); pic.sprite = ZatodBattleHudLayout.Portrait(hero.Id); pic.preserveAspect = true;
                Label(b.transform, "Name", hero.Name, -2, 104, 129, 30, 18);
            }
            NativeButton(panel, "ClearPosition", "Clear selected", 65, 600, 250, 60, () => { if (sameWeek && state.WishSlots[active].UsedThisWeek) { notice.text="This position is acquired until next week."; return; } choices[active]="";Titles(); });
            NativeButton(panel, "SaveWishlist", "Save", 500, 600, 240, 60, () => { client?.SaveSummonWishes(choices); CloseModal(); }); Titles();
        }
        string Summary(SummonResult r) => heroes.Hero(r.HeroDefinitionId).Name + (r.HeroCard ? r.Converted ? " -> " + r.Amount + " Soulstones" : " - NEW " + r.InitialStars + "-Star Hero" : " - " + r.Amount + " Soulstones");
        public void ShowResults(SummonReceipt receipt)
        {
            var panel = Modal("Recruit Results");
            for (int i = 0; i < receipt.Results.Count; i++)
            {
                var result = receipt.Results[i]; float x = 65 + i % 5 * 225, y = 120 + i / 5 * 200;
                var card = Pic(panel, "Result" + i, "summon/hero_icon_bg", x + 45, y, 125, 125);
                var portrait = Pic(card.transform, "Portrait", "summon/unknow_hero_bg", 5, 5, 115, 115); portrait.sprite = ZatodBattleHudLayout.Portrait(result.HeroDefinitionId); portrait.preserveAspect = true;
                Label(panel, "ResultText" + i, Summary(result), x, y + 125, 215, 65, 20);
            }
            Label(panel, "Bonus", "+ " + receipt.Count + " EXP Salve", 60, 540, 1100, 40, 24);
            NativeButton(panel, "RecruitAgain", "Recruit x" + receipt.Count, 460, 600, 280, 60, () => { CloseModal(); Roll(receipt.Count); });
        }
        public void OpenHistory()
        {
            var panel = Modal("Common Portal History"); var scroll = Scroll(panel, "History", out var content); Place((RectTransform)scroll.transform, 60, 105, 1130, 460);
            var records = account.NormalSummon.Operations.Where(x => x.Command == "summon_roll").SelectMany(x => x.Results.Select(r => new { Receipt = x, Result = r })).OrderByDescending(x => x.Result.DrawNumber).Take(200).ToArray();
            content.sizeDelta = new Vector2(0, records.Length * 52);
            for (int i = 0; i < records.Length; i++)
            {
                var row = records[i]; Label(content, "Draw" + row.Result.DrawNumber, "#" + row.Result.DrawNumber + "   " + DateTimeOffset.FromUnixTimeSeconds(row.Receipt.Time).ToString("yyyy-MM-dd HH:mm") + " UTC   " + Summary(row.Result), 5, i * 52, 1110, 48, 22);
            }
            if (records.Length == 0) Label(panel, "Empty", "No recruits yet.", 250, 250, 750, 70, 30);
        }
        public void OpenRules()
        {
            var panel = Modal("Common Portal - Rules and Hero Pool");
            var scroll = Scroll(panel, "Rules", out var content); Place((RectTransform)scroll.transform, 65, 115, 1115, 450);
            string text = "One Hero card in every 10-draw cycle. A 3-Star card within 80 draws; a 3-Star card resets that counter. No increasing chance before the hard guarantee.\nFirst 10 draws include Razor, Ursa, Windranger or Warlock.\nDuplicate cards grant Soulstones by initial stars: 10 / 30 / 80. Existing stones and Hero progress are kept.\nWishlist unlocks after 50 common draws. Each active choice receives 35% within the 3-Star card group; this does not increase the overall 3-Star chance. Each position works once per week.\nReset: Monday " + summons.Data.ResetHour.ToString("D2") + ":00, UTC" + (summons.Data.ResetUtcOffsetMinutes >= 0 ? "+" : "") + (summons.Data.ResetUtcOffsetMinutes / 60f) + ".\nEach draw also grants one EXP Salve.\nBase chances before guarantees: " + string.Join(" / ", summons.Weights.Select(w => (100d * w / summons.Weights.Sum()).ToString("F3") + "%")) + " (1/2/3-Star Hero cards, 1/2/3-Star Soulstones).\n\nHero Pool:\n" + string.Join(", ", summons.Data.Heroes.Select(x => heroes.Hero(x.HeroId).Name));
            var label = Label(content, "RulesText", text, 0, 0, 1100, 900, 24); label.alignment = TextAlignmentOptions.TopLeft; label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Overflow; content.sizeDelta = new Vector2(0, 920);
        }
    }
}
