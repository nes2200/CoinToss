using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CoinToss
{
    // Rolled once when the enemy falls. Browsing the reward list never changes the offers.
    public sealed class VictoryRewards
    {
        private const int OfferPercent = 80;
        public readonly int Gold;
        public readonly List<Relic> Relics;
        public readonly List<BattleCoin> Coins;
        public Relic TakenRelic { get; private set; }
        public BattleCoin? TakenCoin { get; private set; }

        public VictoryRewards(int gold, ICollection<Relic> owned)
        {
            Gold = gold;
            bool offerRelics = Random.Range(0, 100) < OfferPercent;
            bool offerCoins = Random.Range(0, 100) < OfferPercent;
            Relics = offerRelics ? Relic.DrawVictoryRewards(owned) : new List<Relic>();
            Coins = offerCoins
                ? DrawThree(CoinBattle.CreateStartingWallet().Distinct().ToList())
                : new List<BattleCoin>();
        }

        public static List<T> DrawThree<T>(List<T> pool)
        {
            var offers = new List<T>(3);
            while (offers.Count < 3 && pool.Count > 0)
            {
                int index = Random.Range(0, pool.Count);
                offers.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return offers;
        }

        public bool Take(Relic relic)
        {
            if (TakenRelic != null || !Relics.Contains(relic)) return false;
            TakenRelic = relic;
            return true;
        }

        public bool Take(BattleCoin coin)
        {
            if (TakenCoin.HasValue || !Coins.Contains(coin)) return false;
            TakenCoin = coin;
            return true;
        }
    }
}
