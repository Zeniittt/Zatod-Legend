using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Zatod.Heroes
{
    [Serializable] public sealed class SummonPoolEntry { public string HeroId; public int Weight = 100; }
    [Serializable] public sealed class SummonDefinition
    {
        public int SchemaVersion = 1;
        public string ConfigVersion = "zatod-summon-1", PoolId = "common", TicketItemId = "summon_ticket", BonusItemId = "exp_salve";
        public long TicketDiamondPrice = 200;
        // Base weights before hard guarantees. They are not Crystal's displayed effective percentages.
        public int HeroOneWeight = 19980, HeroTwoWeight = 4390, HeroThreeWeight = 800;
        public int StoneOneWeight = 56440, StoneTwoWeight = 14980, StoneThreeWeight = 2500;
        public int StoneMin = 1, StoneMax = 3, WishBasisPoints = 3500;
        public int ResetUtcOffsetMinutes = 420, ResetHour = 5, MaxPurchase = 100;
        public List<string> FirstTenHeroes = new List<string>();
        public List<SummonPoolEntry> Heroes = new List<SummonPoolEntry>();
    }
    [Serializable] public sealed class SummonWishSlot
    {
        public string HeroDefinitionId;
        public bool UsedThisWeek;
        public SummonWishSlot Copy() => (SummonWishSlot)MemberwiseClone();
    }
    [Serializable] public sealed class SummonResult
    {
        public long DrawNumber;
        public string HeroDefinitionId, HeroInstanceId, ItemId;
        public int InitialStars, Amount;
        public bool HeroCard, Converted, WishHit;
    }
    [Serializable] public sealed class SummonReceipt
    {
        public string OperationId, Command, RequestKey, PoolId, ConfigVersion;
        public int Count;
        public long Time, Revision, DiamondsSpent;
        public List<ItemData> Consumed = new List<ItemData>(), Created = new List<ItemData>();
        public List<SummonResult> Results = new List<SummonResult>();
    }
    [Serializable] public sealed class NormalSummonState
    {
        public int SchemaVersion = 1, TenDrawCount, DrawsSinceLastThreeStar;
        public long TotalSummons;
        public bool TenDrawHasHero, FirstTenRewardGranted;
        public string WishWeekKey;
        public List<SummonWishSlot> WishSlots = new List<SummonWishSlot> { new SummonWishSlot(), new SummonWishSlot() };
        // Durable deduplication is independent of the 200-row UI history projection.
        public List<SummonReceipt> Operations = new List<SummonReceipt>();
        public NormalSummonState Copy()
        {
            var copy = (NormalSummonState)MemberwiseClone();
            copy.WishSlots = WishSlots.Select(w => w.Copy()).ToList();
            copy.Operations = Operations.ToList();
            return copy;
        }
    }
    public sealed class SummonCatalog
    {
        public const int HeroGuarantee = 10, ThreeStarGuarantee = 80, WishUnlock = 50;
        readonly HeroCatalog catalog;
        public SummonDefinition Data { get; }
        public string Key { get; }
        public SummonCatalog(SummonDefinition data, HeroCatalog catalog)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            HeroCatalog.Require(data.SchemaVersion == 1 && !string.IsNullOrWhiteSpace(data.ConfigVersion) && data.PoolId == "common", "Invalid common summon config.");
            HeroCatalog.Require(data.TicketDiamondPrice > 0 && data.MaxPurchase > 0 && data.MaxPurchase <= 1000, "Invalid ticket price/limit.");
            HeroCatalog.Require(data.StoneMin >= 1 && data.StoneMax >= data.StoneMin && data.StoneMax <= 100, "Invalid stone amount range.");
            HeroCatalog.Require(data.WishBasisPoints >= 0 && data.WishBasisPoints * 2 < 10000 && Math.Abs(data.ResetUtcOffsetMinutes) <= 840 && data.ResetHour >= 0 && data.ResetHour < 24, "Invalid wishlist policy.");
            HeroCatalog.Require(catalog.Item(data.TicketItemId).ItemKind == ItemKind.Consumable && catalog.Item(data.BonusItemId).HeroExpValue > 0, "Invalid summon ticket/bonus item.");
            HeroCatalog.Require(data.Heroes != null && data.Heroes.Count > 0 && data.Heroes.Select(x => x.HeroId).Distinct(StringComparer.Ordinal).Count() == data.Heroes.Count, "Summon pool requires unique Hero IDs.");
            foreach (var row in data.Heroes)
            {
                var h = catalog.Hero(row.HeroId);
                HeroCatalog.Require(row.Weight > 0 && h.InitialStars >= 1 && h.InitialStars <= 3 && !string.IsNullOrEmpty(h.SoulstoneItemId), "Invalid summon Hero: " + row.HeroId);
                HeroCatalog.Require(new InventoryCatalog(catalog).Rule(h.InitialStars).ConvertStones > 0, "Missing duplicate conversion rule.");
            }
            for (int star = 1; star <= 3; star++) HeroCatalog.Require(data.Heroes.Any(x => catalog.Hero(x.HeroId).InitialStars == star), "Summon pool needs all three star groups.");
            HeroCatalog.Require(data.FirstTenHeroes != null && data.FirstTenHeroes.Count == 4 && data.FirstTenHeroes.Distinct().Count() == 4 && data.FirstTenHeroes.All(id => data.Heroes.Any(h => h.HeroId == id) && catalog.Hero(id).InitialStars == 3), "First ten must reference four three-star pool Heroes.");
            var weights = Weights;
            HeroCatalog.Require(weights.All(x => x > 0) && weights.Sum(x => (long)x) <= int.MaxValue, "Invalid summon category weights.");
            HeroCatalog.Require(data.Heroes.Sum(x => (long)x.Weight) <= int.MaxValue, "Summon Hero weights overflow.");
            string canonical = string.Join(";", new[] { data.ConfigVersion, data.PoolId, data.TicketItemId, data.BonusItemId,
                data.TicketDiamondPrice.ToString(CultureInfo.InvariantCulture), string.Join(",", Weights), data.StoneMin.ToString(), data.StoneMax.ToString(),
                data.WishBasisPoints.ToString(), data.ResetUtcOffsetMinutes.ToString(), data.ResetHour.ToString(), data.MaxPurchase.ToString(),
                string.Join(",", data.FirstTenHeroes), string.Join(",", data.Heroes.Select(x => x.HeroId + ":" + x.Weight + ":" + catalog.Hero(x.HeroId).InitialStars + ":" + catalog.Hero(x.HeroId).SoulstoneItemId + ":" + new InventoryCatalog(catalog).Rule(catalog.Hero(x.HeroId).InitialStars).ConvertStones)) });
            using (var hash = SHA256.Create()) Key = data.ConfigVersion + "-" + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(canonical))).Replace("-", "").ToLowerInvariant();

        }
        public int[] Weights => new[] { Data.HeroOneWeight, Data.HeroTwoWeight, Data.HeroThreeWeight, Data.StoneOneWeight, Data.StoneTwoWeight, Data.StoneThreeWeight };
        public string WeekKey(long now)
        {
            var local = DateTimeOffset.FromUnixTimeSeconds(now).ToOffset(TimeSpan.FromMinutes(Data.ResetUtcOffsetMinutes)).AddHours(-Data.ResetHour);
            int days = ((int)local.DayOfWeek + 6) % 7;
            return local.Date.AddDays(-days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        public void Initialize(CharacterData account)
        {
            account.NormalSummon ??= new NormalSummonState();
            var state = account.NormalSummon;
            state.WishSlots ??= new List<SummonWishSlot> { new SummonWishSlot(), new SummonWishSlot() };
            state.Operations ??= new List<SummonReceipt>();
            HeroCatalog.Require(state.SchemaVersion == 1 && state.TotalSummons >= 0 && state.TenDrawCount >= 0 && state.TenDrawCount < HeroGuarantee && state.TenDrawCount == state.TotalSummons % HeroGuarantee && state.DrawsSinceLastThreeStar >= 0 && state.DrawsSinceLastThreeStar < ThreeStarGuarantee, "Invalid saved summon counters.");
            HeroCatalog.Require(state.WishSlots.Count == 2 && state.WishSlots.All(x => x != null), "Invalid saved wishlist.");
            HeroCatalog.Require(state.WishSlots.Where(x => !string.IsNullOrEmpty(x.HeroDefinitionId)).Select(x => x.HeroDefinitionId).Distinct().Count() == state.WishSlots.Count(x => !string.IsNullOrEmpty(x.HeroDefinitionId)), "Duplicate saved wish Hero.");
            HeroCatalog.Require(state.Operations.All(x => x != null && Guid.TryParseExact(x.OperationId, "D", out _)) && state.Operations.Select(x => x.OperationId).Distinct().Count() == state.Operations.Count, "Invalid summon receipts.");
            CurrencyBalance.GetDiamond(account);
        }
        public void RefreshWeek(NormalSummonState state, long now)
        {
            string week = WeekKey(now);
            if (state.WishWeekKey == week) return;
            foreach (var slot in state.WishSlots) slot.UsedThisWeek = false;
            state.WishWeekKey = week;
        }
        public bool CanWish(string id) => Data.Heroes.Any(x => x.HeroId == id) && catalog.Hero(id).InitialStars == 3;
        public void SetWishes(NormalSummonState state, string[] selected)
        {
            HeroCatalog.Require(state.TotalSummons >= WishUnlock, "Wishlist unlocks after 50 common draws.");
            HeroCatalog.Require(selected != null && selected.Length == 2, "Wishlist requires two positions.");
            var nonempty = selected.Where(x => !string.IsNullOrEmpty(x)).ToArray();
            HeroCatalog.Require(nonempty.Distinct().Count() == nonempty.Length && selected.Select((id, i) => string.IsNullOrEmpty(id) || CanWish(id) || state.WishSlots[i].UsedThisWeek && state.WishSlots[i].HeroDefinitionId == id).All(x => x), "Choose distinct three-star pool Heroes.");
            for (int i = 0; i < 2; i++)
                HeroCatalog.Require(!state.WishSlots[i].UsedThisWeek || state.WishSlots[i].HeroDefinitionId == selected[i], "An acquired wishlist position is locked until next week.");
            for (int i = 0; i < 2; i++) state.WishSlots[i].HeroDefinitionId = selected[i];
        }
        public static int SecureIndex(int max)
        {
            if (max < 1) throw new ArgumentOutOfRangeException(nameof(max));
            using (var rng = RandomNumberGenerator.Create())
            {
                var bytes = new byte[4]; uint value, limit = uint.MaxValue - uint.MaxValue % (uint)max;
                do { rng.GetBytes(bytes); value = BitConverter.ToUInt32(bytes, 0); } while (value >= limit);
                return (int)(value % (uint)max);
            }
        }
        int Pick(int[] weights, Func<int, int> random)
        {
            int n = random(checked((int)weights.Sum(x => (long)x)));
            HeroCatalog.Require(n >= 0 && n < weights.Sum(x => (long)x), "Invalid random sample.");
            for (int i = 0; i < weights.Length; i++) { if (n < weights[i]) return i; n -= weights[i]; }
            throw new InvalidOperationException("Empty weighted pool.");
        }
        string Hero(int stars, NormalSummonState state, Func<int, int> random, bool heroCard)
        {
            var entries = Data.Heroes.Where(x => catalog.Hero(x.HeroId).InitialStars == stars).ToArray();
            if (heroCard && stars == 3 && state.TotalSummons >= WishUnlock)
            {
                var active = state.WishSlots.Where(x => !x.UsedThisWeek && !string.IsNullOrEmpty(x.HeroDefinitionId) && CanWish(x.HeroDefinitionId)).ToArray();
                int wishRoll = random(10000);
                for (int i = 0; i < active.Length; i++) if (wishRoll < (i + 1) * Data.WishBasisPoints) return active[i].HeroDefinitionId;
                entries = entries.Where(x => active.All(w => w.HeroDefinitionId != x.HeroId)).ToArray();
            }
            HeroCatalog.Require(entries.Length > 0, "No remaining Hero in summon group.");
            return entries[Pick(entries.Select(x => x.Weight).ToArray(), random)].HeroId;
        }
        public SummonResult Roll(CharacterData account, Func<int, int> random = null)
        {
            random ??= SecureIndex;
            var state = account.NormalSummon;
            bool first = !state.FirstTenRewardGranted && state.TotalSummons == 9;
            int category;
            string id;
            if (first) { category = 2; id = Data.FirstTenHeroes[random(Data.FirstTenHeroes.Count)]; }
            else
            {
                category = state.DrawsSinceLastThreeStar == ThreeStarGuarantee - 1 ? 2 : Pick(Weights, random);
                if (state.TenDrawCount == HeroGuarantee - 1 && !state.TenDrawHasHero && category >= 3)
                    category = Pick(Weights.Take(3).ToArray(), random);
                id = Hero(category % 3 + 1, state, random, category < 3);
            }
            var definition = catalog.Hero(id);
            var result = new SummonResult { DrawNumber = checked(state.TotalSummons + 1), HeroDefinitionId = id, InitialStars = definition.InitialStars, HeroCard = category < 3, Amount = 1 };
            if (result.HeroCard)
            {
                var wish = state.WishSlots.FirstOrDefault(x => x.HeroDefinitionId == id && !x.UsedThisWeek);
                if (wish != null && state.TotalSummons >= WishUnlock) { wish.UsedThisWeek = true; result.WishHit = true; }
                var existing = account.HeroDesk.FirstOrDefault(h => h.HeroDefinitionId == id);
                if (existing != null)
                {
                    result.Converted = true; result.ItemId = definition.SoulstoneItemId;
                    result.Amount = new InventoryCatalog(catalog).Rule(definition.InitialStars).ConvertStones;
                }
                else
                {
                    var hero = catalog.CreateHero(id, Guid.NewGuid().ToString("D")); hero.Stars = definition.InitialStars;
                    account.HeroDesk.Add(hero); result.HeroInstanceId = hero.HeroInstanceId;
                }
                if (Data.FirstTenHeroes.Contains(id) && state.TotalSummons < 10) state.FirstTenRewardGranted = true;
            }
            else { result.ItemId = definition.SoulstoneItemId; result.Amount = Data.StoneMin + random(Data.StoneMax - Data.StoneMin + 1); }
            state.TotalSummons++;
            state.DrawsSinceLastThreeStar = result.HeroCard && definition.InitialStars == 3 ? 0 : state.DrawsSinceLastThreeStar + 1;
            state.TenDrawHasHero |= result.HeroCard;
            if (++state.TenDrawCount == HeroGuarantee) { state.TenDrawCount = 0; state.TenDrawHasHero = false; }
            return result;
        }
    }
}
