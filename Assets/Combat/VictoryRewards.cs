using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CoinToss
{
    public enum ItemGrade { Normal = 0, Rare = 1, Boss = 2 }

    public static class ItemGradeText
    {
        public static string Prefix(this ItemGrade grade) => grade switch
        {
            ItemGrade.Rare => "[희귀] ",
            ItemGrade.Boss => "[보스] ",
            _ => ""
        };
    }

    // Rolled once when the enemy falls. Browsing the reward list never changes the offers.
    public sealed class VictoryRewards
    {
        private const int OfferPercent = 80;
        public readonly int Stakes;
        public readonly List<Relic> Relics;
        public readonly List<BattleCoin> Coins;
        public readonly RoomKind Kind;
        public bool CanTakeRelic => TakenRelic == null && (Kind != RoomKind.Elite || !TakenCoin.HasValue);
        public bool CanTakeCoin => !TakenCoin.HasValue && (Kind != RoomKind.Elite || TakenRelic == null);
        public Relic TakenRelic { get; private set; }
        public BattleCoin? TakenCoin { get; private set; }

        public VictoryRewards(int stakes, ICollection<Relic> owned, RoomKind kind = RoomKind.Battle)
        {
            Kind = kind;
            Stakes = kind == RoomKind.Boss ? 30 : kind == RoomKind.Elite ? 18 : stakes;
            if (kind == RoomKind.Elite || kind == RoomKind.Boss)
            {
                Relics = new List<Relic>();
                Coins = new List<BattleCoin>();
                if (kind == RoomKind.Boss)
                {
                    Relics.Add(DrawRelic(owned, Relic.Compass, Relic.Goblet));
                    Coins.Add(DrawGradedCoin(CoinGrade.Gold));
                }
                Relics.Add(DrawRelic(owned, Relic.Receipt, Relic.Thimble, Relic.WhiteGlove));
                Coins.Add(DrawGradedCoin(CoinGrade.Silver));
                return;
            }
            bool offerRelics = Random.Range(0, 100) < OfferPercent;
            bool offerCoins = Random.Range(0, 100) < OfferPercent;
            Relics = offerRelics ? Relic.DrawOffers(owned, count: 1) : new List<Relic>();
            Coins = offerCoins
                ? DrawCoinOffers(count: 1)
                : new List<BattleCoin>();
        }

        private static Relic DrawRelic(ICollection<Relic> owned, params Relic[] tier)
        {
            var missing = tier.Where(relic => !owned.Contains(relic) &&
                (relic.Reforged == null || !owned.Contains(relic.Reforged))).ToArray();
            // After collecting this tier, another copy contributes its effect again.
            var pool = missing.Length > 0 ? missing : tier;
            return pool[Random.Range(0, pool.Length)];
        }

        private static BattleCoin DrawGradedCoin(CoinGrade grade)
        {
            CoinEffect[] faces = { CoinEffect.Attack, CoinEffect.Guard, CoinEffect.Heal, CoinEffect.Drain };
            int heads = Random.Range(0, faces.Length);
            int tails = (heads + Random.Range(1, faces.Length)) % faces.Length;
            return new BattleCoin(faces[heads], faces[tails], grade: grade);
        }

        public static List<BattleCoin> DrawCoinOffers(int count) =>
            DrawOffers(CoinBattle.CreateStartingWallet()
                .Select(coin => new BattleCoin(coin.Heads, coin.Tails)).Distinct().ToList(), count);

        public static List<T> DrawOffers<T>(List<T> pool, int count)
        {
            var offers = new List<T>(count);
            while (offers.Count < count && pool.Count > 0)
            {
                int index = Random.Range(0, pool.Count);
                offers.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return offers;
        }

        public bool Take(Relic relic)
        {
            if (!CanTakeRelic || !Relics.Contains(relic)) return false;
            TakenRelic = relic;
            return true;
        }

        public bool Take(BattleCoin coin)
        {
            if (!CanTakeCoin || !Coins.Contains(coin)) return false;
            TakenCoin = coin;
            return true;
        }
    }
}
