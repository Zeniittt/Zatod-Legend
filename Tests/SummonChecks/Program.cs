using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Zatod.Heroes;
using Zatod.Combat;

static class Program
{
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
    static int checks;
    static void Check(bool value, string why) { checks++; if (!value) throw new Exception(why); }
    static void Reject(Action action, string why) { bool fail = false; try { action(); } catch (ArgumentException) { fail = true; } Check(fail, why); }
    static T Read<T>(string p) => JsonSerializer.Deserialize<T>(File.ReadAllText(p), Json);
    static string Dump<T>(T value) => JsonSerializer.Serialize(value, Json);
    static void Main()
    {
        string data = "Unity/Assets/Zatod/Resources/Data";
        var all = new HeroCatalogData();
        foreach (var name in new[] { "Stats", "Items", "Skills", "Heroes", "Monsters", "Buffs", "CraftRecipes", "StarRules" })
        {
            var part = Read<HeroCatalogData>(Path.Combine(data, name + ".txt"));
            var field = typeof(HeroCatalogData).GetField(name); field.SetValue(all, field.GetValue(part));
            all.ConfigVersion = part.ConfigVersion;
            if (name == "Heroes") all.UseExpandedCombatRules = part.UseExpandedCombatRules;
        }
        var heroes = new HeroCatalog(all);
        var config = Read<SummonDefinition>(Path.Combine(data, "Summon.txt"));
        var summons = new SummonCatalog(config, heroes);
        var campaign = new CampaignCatalog(Read<CampaignDefinition>(Path.Combine(data, "Campaigns.txt")), heroes);
        long now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        CharacterData Fresh() { var x = campaign.CreateDemoCharacter(heroes); x.CharacterId = Guid.NewGuid().ToString("D"); summons.Initialize(x); return x; }
        ZatodPlayerSession Session(CharacterData x) => new ZatodPlayerSession(heroes, campaign, Guid.NewGuid().ToString("D"), x, clock: () => now);
        var a = Fresh(); var session = Session(a); var inv = new ItemInventory(a, heroes);
        Check(CurrencyBalance.GetDiamond(a) == 0 && a.NormalSummon.TotalSummons == 0, "Migration grants no currency/draws.");
        CurrencyBalance.AddGold(a, 1234); CurrencyBalance.AddDiamond(a, 10000);
        string op = Guid.NewGuid().ToString("D"), before = Dump(a); bool failed = false;
        try { session.SummonOperation(summons, "summon_buy", 10, null, summons.Key, op, () => throw new IOException("disk")); } catch (IOException) { failed = true; }
        Check(failed && before == Dump(a), "Purchase rollback restores all state/currency/GUIDs.");
        var buy = session.SummonOperation(summons, "summon_buy", 10, null, summons.Key, op);
        Check(CurrencyBalance.GetDiamond(a) == 8000 && CurrencyBalance.GetGold(a) == 1234 && buy.Created.Count == 10, "Purchase spends Diamond only.");
        Check(ReferenceEquals(buy, session.SummonOperation(summons, "summon_buy", 10, null, summons.Key, op)), "Purchase retry returns receipt.");
        Reject(() => session.SummonOperation(summons, "summon_buy", 1, null, summons.Key, op), "Payload reuse rejected.");
        before = Dump(a); op = Guid.NewGuid().ToString("D"); failed = false;
        try { session.SummonOperation(summons, "summon_roll", 10, null, summons.Key, op, () => throw new IOException("disk"), max => max - 1); } catch (IOException) { failed = true; }
        Check(failed && before == Dump(a), "Failed x10 restores HeroDesk/items/counters/receipt.");
        var roll = session.SummonOperation(summons, "summon_roll", 10, null, summons.Key, op, random: max => max - 1);
        Check(roll.Results.Count == 10 && roll.Consumed.Count == 10 && a.NormalSummon.TenDrawCount == 0 && !a.NormalSummon.TenDrawHasHero, "X10 resets both cycle fields.");
        Check(roll.Results.Any(x => x.HeroCard && config.FirstTenHeroes.Contains(x.HeroDefinitionId)) && a.NormalSummon.FirstTenRewardGranted, "First ten guaranteed Hero.");
        Check(a.Inventory.Count(x => x.ItemId == "exp_salve") == 10, "One Salve per draw.");
        before = Dump(a); Check(ReferenceEquals(roll, session.SummonOperation(summons, "summon_roll", 10, null, summons.Key, op)) && before == Dump(a), "Roll retry changes nothing.");
        Reject(() => session.SummonOperation(summons, "summon_roll", 2, null, summons.Key, Guid.NewGuid().ToString("D")), "Invalid draw count.");
        Reject(() => session.SummonOperation(summons, "summon_roll", 1, null, "stale", Guid.NewGuid().ToString("D")), "Stale config rejected.");
        Reject(() => session.SummonOperation(summons, "summon_roll", 1, null, summons.Key, Guid.NewGuid().ToString("D")), "Missing tickets rejected.");
        a = Fresh(); session = Session(a); inv = new ItemInventory(a, heroes);
        inv.AddItemByItemId(config.TicketItemId, 10); inv.AddItemByItemId(heroes.Hero("razor").SoulstoneItemId, 25);
        int Three(int max) => max == summons.Weights.Sum() ? config.HeroOneWeight + config.HeroTwoWeight : 0;
        roll = session.SummonOperation(summons, "summon_roll", 10, null, summons.Key, Guid.NewGuid().ToString("D"), random: Three);
        Check(a.HeroDesk.Count(x => x.HeroDefinitionId == "razor") == 1, "No duplicate Hero definitions in x10.");
        Check(roll.Results.Count(x => x.Converted) == 9 && a.Inventory.Count(x => x.ItemId == heroes.Hero("razor").SoulstoneItemId) == 745, "New card then duplicates add 720 stones, preserve original25.");
        var razor = a.HeroDesk.Single(x => x.HeroDefinitionId == "razor");
        Check(razor.Stars == 3 && razor.Level == 1 && razor.Exp == 0 && razor.EquippedItems.Count == 0 && razor.AbsorbedItems.Count == 0, "Card creates correct initial Hero, no Recruit fees.");
        razor.Stars = 5; string guid = razor.HeroInstanceId; inv.AddItemByItemId(config.TicketItemId);
        roll = session.SummonOperation(summons, "summon_roll", 1, null, summons.Key, Guid.NewGuid().ToString("D"), random: Three);
        Check(roll.Results[0].Amount == 80 && razor.Stars == 5 && razor.HeroInstanceId == guid, "Max star duplicates use initial-star conversion.");
        a.NormalSummon.TotalSummons = 19; a.NormalSummon.TenDrawCount = 9; a.NormalSummon.TenDrawHasHero = false; a.NormalSummon.DrawsSinceLastThreeStar = 79;
        inv.AddItemByItemId(config.TicketItemId);
        roll = session.SummonOperation(summons, "summon_roll", 1, null, summons.Key, Guid.NewGuid().ToString("D"), random: max => max - 1);
        Check(roll.Results[0].HeroCard && roll.Results[0].InitialStars == 3 && a.NormalSummon.DrawsSinceLastThreeStar == 0 && a.NormalSummon.TenDrawCount == 0, "Coincident guarantees yield one three-star result.");
        inv.AddItemByItemId(config.TicketItemId); session.SummonOperation(summons, "summon_roll", 1, null, summons.Key, Guid.NewGuid().ToString("D"), random: max => 0);
        Check(a.NormalSummon.TenDrawCount == 1 && a.NormalSummon.TenDrawHasHero, "Early card does not reset cycle.");
        Reject(() => session.SummonOperation(summons, "summon_wish", 0, new[] { "razor", "ursa" }, summons.Key, Guid.NewGuid().ToString("D")), "Wishlist locked before50.");
        a.NormalSummon.TotalSummons = 50; a.NormalSummon.TenDrawCount = 0; a.NormalSummon.TenDrawHasHero = false;
        session.SummonOperation(summons, "summon_wish", 0, new[] { "razor", "ursa" }, summons.Key, Guid.NewGuid().ToString("D"));
        inv.AddItemByItemId(config.TicketItemId);
        roll = session.SummonOperation(summons, "summon_roll", 1, null, summons.Key, Guid.NewGuid().ToString("D"), random: Three);
        Check(roll.Results[0].WishHit && roll.Results[0].Converted && a.NormalSummon.WishSlots[0].UsedThisWeek, "Duplicate card consumes wishlist effect.");
        Reject(() => session.SummonOperation(summons, "summon_wish", 0, new[] { "wr", "ursa" }, summons.Key, Guid.NewGuid().ToString("D")), "Used slot locked.");
        Reject(() => session.SummonOperation(summons, "summon_wish", 0, new[] { "ursa", "ursa" }, summons.Key, Guid.NewGuid().ToString("D")), "Duplicate wishes rejected.");
        string week = a.NormalSummon.WishWeekKey; now += 7 * 86400;
        session.SummonOperation(summons, "summon_wish", 0, new[] { "razor", "ursa" }, summons.Key, Guid.NewGuid().ToString("D"));
        Check(a.NormalSummon.WishWeekKey != week && a.NormalSummon.WishSlots.All(x => !x.UsedThisWeek) && a.NormalSummon.WishSlots[0].HeroDefinitionId == "razor", "Week refresh retains choices.");
        long boundary = new DateTimeOffset(2026, 11, 29, 21, 59, 59, TimeSpan.Zero).ToUnixTimeSeconds();
        Check(summons.WeekKey(boundary) != summons.WeekKey(boundary + 1), "Monday05:00 UTC+7 boundary.");
        string dir = Path.Combine("Artifacts/D41Checks", "store-" + Guid.NewGuid().ToString("N"));
        PlayerDatabaseStore Store() => new PlayerDatabaseStore(Path.Combine(dir, "datas.json"), db => Dump(db), text => JsonSerializer.Deserialize<PlayerDatabase>(text, Json), x => { heroes.Bind(x); summons.Initialize(x); });
        var store = Store(); var owned = store.Register("summon_test", "pass", Fresh); session = Session(owned); CurrencyBalance.AddDiamond(owned, 1000); op = Guid.NewGuid().ToString("D");
        session.SummonOperation(summons, "summon_buy", 1, null, summons.Key, op, () => store.Save(owned));
        owned = Store().Login("summon_test", "pass"); var restored = owned.NormalSummon.Operations.Single(x => x.OperationId == op); long revision = owned.Revision; session = Session(owned);
        Check(ReferenceEquals(restored, session.SummonOperation(summons, "summon_buy", 1, null, summons.Key, op)) && owned.Revision == revision && CurrencyBalance.GetDiamond(owned) == 800, "Restart retry durable, no double charge.");
        var legacy = Fresh(); legacy.NormalSummon = null; legacy.Currencies.RemoveAll(x => x.Type == CurrencyType.Diamond);
        string legacyHeroes = Dump(legacy.HeroDesk); summons.Initialize(legacy);
        Check(legacy.NormalSummon.TotalSummons == 0 && CurrencyBalance.GetDiamond(legacy) == 0 && Dump(legacy.HeroDesk) == legacyHeroes, "Legacy account initializes without rewards/progress loss.");
        var changedConfig = JsonSerializer.Deserialize<SummonDefinition>(Dump(config), Json); changedConfig.TicketDiamondPrice++;
        var changedCatalog = new SummonCatalog(changedConfig, heroes);
        Check(changedCatalog.Key != summons.Key && ReferenceEquals(restored, session.SummonOperation(changedCatalog, "summon_buy", 1, null, summons.Key, op)), "Committed retry survives a pool/config update.");
        a = Fresh(); session = Session(a);
        session.BeginCampaign("chapter_one_stage_1", a.HeroDesk.Take(5).Select(x => x.HeroInstanceId), 117, Guid.NewGuid().ToString("N"));
        Reject(() => session.SummonOperation(summons, "summon_buy", 1, null, summons.Key, Guid.NewGuid().ToString("D")), "Campaign blocks new summon transactions.");
        session.CancelCampaign();
        a = Fresh(); var seeded = new Random(117); var counts = new long[6]; int block = 0, distance = 0, maxDistance = 0;
        for (int n = 0; n < 100000; n++)
        {
            var result = summons.Roll(a, seeded.Next); counts[(result.HeroCard ? 0 : 3) + result.InitialStars - 1]++;
            if (result.HeroCard) block++; distance++;
            if (result.HeroCard && result.InitialStars == 3) { maxDistance = Math.Max(maxDistance, distance); distance = 0; }
            Check(distance < 80, "Hard guarantee interval.");
            if ((n + 1) % 10 == 0) { Check(block > 0 && a.NormalSummon.TenDrawCount == 0 && !a.NormalSummon.TenDrawHasHero, "Each cycle Hero/reset."); block = 0; }
        }
        Directory.CreateDirectory("Artifacts/D41Checks"); File.WriteAllText("Artifacts/D41Checks/core.json", Dump(new { Checks = checks, Counts = counts, MaxThreeStarInterval = maxDistance, BaseWeights = summons.Weights, Pool = config.Heroes.Count }));
        Console.WriteLine($"[D41Summon] PASS / {checks} checks / max3={maxDistance} / rates={string.Join(',', counts.Select(x => (x / 1000.0).ToString("F3")))}");
    }
}
