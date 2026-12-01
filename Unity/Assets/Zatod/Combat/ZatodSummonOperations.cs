using System;
using System.Collections.Generic;
using System.Linq;
using Zatod.Heroes;

namespace Zatod.Combat
{
    public sealed partial class ZatodPlayerSession
    {
        public SummonReceipt SummonOperation(SummonCatalog summons, string command, int count, string[] wishes,
            string configVersion, string operationId, Action persist = null, Func<int, int> random = null)
        {
            if (!Guid.TryParseExact(operationId, "D", out var parsed) || parsed == Guid.Empty) throw new ArgumentException("Summon operation requires a GUID.");
            operationId = parsed.ToString("D");
            summons.Initialize(Account);
            string key = command + "\n" + count + "\n" + configVersion + "\n" + string.Join("|", wishes ?? Array.Empty<string>());
            var old = Account.NormalSummon.Operations.SingleOrDefault(x => x.OperationId == operationId);
            if (old != null)
            {
                if (old.RequestKey != key) throw new ArgumentException("Operation ID reused with another summon request.");
                return old;
            }
            if (issued.Count > 0) throw new ArgumentException("Finish or cancel the battle before summoning.");
            if (configVersion != summons.Key) throw new ArgumentException("Summon pool changed. Use a matching build and retry with a new request.");
            if (command != "summon_roll" && command != "summon_buy" && command != "summon_wish") throw new ArgumentException("Unknown summon operation.");
            if (command == "summon_roll" && count != 1 && count != 10) throw new ArgumentException("Choose one or ten draws.");
            if (command == "summon_buy" && (count < 1 || count > summons.Data.MaxPurchase)) throw new ArgumentException("Invalid ticket purchase amount.");
            if (command != "summon_wish" && wishes != null && wishes.Length > 0) throw new ArgumentException("Unexpected wishlist in summon request.");
            if (command == "summon_wish" && count != 0) throw new ArgumentException("Unexpected wishlist count.");
            new ItemInventory(Account, catalog).Validate();
            var before = Account.NormalSummon.Copy();
            var economy = new EconomyCheckpoint(Account);
            var inventory = Account.Inventory.ToList();
            var heroes = Account.HeroDesk.ToList();
            try
            {
                summons.RefreshWeek(Account.NormalSummon, Now);
                var receipt = new SummonReceipt { OperationId = operationId, Command = command, RequestKey = key,
                    PoolId = summons.Data.PoolId, ConfigVersion = configVersion, Count = count, Time = Now };
                var items = new ItemInventory(Account, catalog);
                if (command == "summon_buy")
                {
                    receipt.DiamondsSpent = checked(summons.Data.TicketDiamondPrice * count);
                    CurrencyBalance.AddDiamond(Account, -receipt.DiamondsSpent);
                    receipt.Created.AddRange(items.AddItemByItemId(summons.Data.TicketItemId, count));
                }
                else if (command == "summon_wish") summons.SetWishes(Account.NormalSummon, wishes);
                else
                {
                    var tickets = Account.Inventory.Where(i => i.ItemId == summons.Data.TicketItemId).OrderBy(i => i.Id, StringComparer.Ordinal).Take(count).ToArray();
                    if (tickets.Length != count) throw new ArgumentException("Not enough summon tickets. Buy tickets first.");
                    foreach (var ticket in tickets) { Account.Inventory.Remove(ticket); receipt.Consumed.Add(ticket); }
                    for (int n = 0; n < count; n++)
                    {
                        var result = summons.Roll(Account, random);
                        if (!string.IsNullOrEmpty(result.ItemId)) receipt.Created.AddRange(items.AddItemByItemId(result.ItemId, result.Amount));
                        receipt.Created.AddRange(items.AddItemByItemId(summons.Data.BonusItemId));
                        receipt.Results.Add(result);
                    }
                }
                receipt.Revision = ++Account.Revision;
                Account.NormalSummon.Operations.Add(receipt);
                summons.Initialize(Account);
                new ItemInventory(Account, catalog).Validate();
                persist?.Invoke();
                return receipt;
            }
            catch
            {
                Account.NormalSummon = before; Account.HeroDesk = heroes; Account.Inventory = inventory; economy.Restore();
                throw;
            }
        }
    }
}
