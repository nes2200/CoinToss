using System;
using System.Collections.Generic;

namespace CoinToss
{
    // Persistent for one expedition. Combat owns its own HP and Fate until victory.
    internal sealed class RunState
    {
        private readonly List<Relic> relics = new();
        private readonly List<BattleCoin> wallet = new();
        private readonly List<string> log = new();
        private readonly List<MapRoom> route = new();

        public RunCharacter Character { get; private set; }
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public int Fate { get; private set; }
        public int Stakes { get; private set; }
        public int Victories { get; private set; }
        public IReadOnlyList<Relic> OwnedRelics => relics;
        public IReadOnlyList<BattleCoin> Wallet => wallet;
        public IReadOnlyList<string> Log => log;
        public ExpeditionMap Map { get; private set; }
        public IReadOnlyList<MapRoom> Route => route;
        public MapRoom CurrentRoom => route.Count == 0 ? null : route[route.Count - 1];
        public VictoryRewards Rewards { get; private set; }

        public void Start(RunCharacter selected, Relic starter, int seed)
        {
            if (Character != null) throw new InvalidOperationException("이미 시작한 여정입니다.");
            Character = selected;
            Health = MaxHealth = selected.Health;
            Fate = selected.Fate;
            wallet.AddRange(CoinBattle.CreateStartingWallet(selected));
            relics.Add(starter);
            log.Add($"{selected.Name} · {selected.Ability} — {selected.Story}");
            if (selected == RunCharacter.Traveler) log.Add($"시작 유물 · {starter.Name}");
            OpenMap(seed);
        }

        private void OpenMap(int seed)
        {
            Map = ExpeditionMap.Generate(seed);
            route.Clear();
        }

        public void NextMap()
        {
            if (CurrentRoom?.Floor == ExpeditionMap.Floors)
                OpenMap(new Random(Map.Seed).Next());
        }

        public bool TryEnter(MapRoom room)
        {
            if (!Map.CanEnter(CurrentRoom, room)) return false;
            route.Add(room);
            return true;
        }

        public CoinBattle CreateBattle() =>
            new CoinBattle(relics, CurrentRoom.Kind, Victories, wallet, MaxHealth, Health, Fate, Character);

        public void LogBattleEvent(int turn, string entry) =>
            log.Add($"{CurrentRoom.Floor}층 · {turn}턴   {entry}");

        public void FillFate() => Fate = CoinBattle.FullFate;

        public int RestHealth => Math.Min(MaxHealth, Health + MaxHealth * 2 / 5);
        public const int MealBonus = 2;

        public void Rest(bool meal)
        {
            if (meal)
            {
                Health += MealBonus;
                MaxHealth += MealBonus;
            }
            else Health = RestHealth;
        }

        public List<Relic> DrawRelics(int count) => Relic.DrawOffers(relics, count);
        public bool Owns(Relic relic) => relics.Contains(relic);

        public bool TryBuyRelic(Relic relic, int price)
        {
            if (price < 0 || Stakes < price || Owns(relic)) return false;
            Stakes -= price;
            relics.Add(relic);
            return true;
        }

        public bool TryBuyCoin(BattleCoin coin, int price)
        {
            if (price < 0 || Stakes < price) return false;
            Stakes -= price;
            wallet.Add(coin);
            return true;
        }

        public bool TrySellCoin(BattleCoin coin, int value)
        {
            if (value < 0 || wallet.Count <= CoinBattle.HandSize || !wallet.Remove(coin)) return false;
            Stakes += value;
            return true;
        }

        public bool TryReforge(Relic relic)
        {
            int index = relics.IndexOf(relic);
            if (index < 0 || relic.Reforged == null) return false;
            relics[index] = relic.Reforged;
            return true;
        }

        public bool TryUpgrade(int slot)
        {
            if (slot < 0 || slot >= wallet.Count || !wallet[slot].CanUpgrade) return false;
            wallet[slot] = wallet[slot].Upgrade();
            return true;
        }

        public void BeginRewards(int baseStakes)
        {
            if (Rewards != null) return;
            Rewards = new VictoryRewards(Math.Max(1, baseStakes), relics, CurrentRoom.Kind);
            Stakes += Rewards.Stakes;
        }

        public bool TryClaim(Relic relic)
        {
            if (Rewards == null || !Rewards.Take(relic)) return false;
            relics.Add(relic);
            return true;
        }

        public bool TryClaim(BattleCoin coin)
        {
            if (Rewards == null || !Rewards.Take(coin)) return false;
            wallet.Add(coin);
            return true;
        }

        public void CompleteVictory(CoinBattle battle)
        {
            if (Rewards == null) return;
            Health = battle.Health;
            Fate = battle.Fate;
            Victories++;
            Rewards = null;
        }
    }
}
