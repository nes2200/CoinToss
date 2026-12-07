using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoinToss
{
    public enum CoinEffect { Attack, Guard, Heal, Drain }

    public readonly struct BattleCoin
    {
        public readonly CoinEffect Heads;
        public readonly CoinEffect Tails;
        public string Name => $"{CoinBattle.NameOf(Heads)} / {CoinBattle.NameOf(Tails)}";

        public BattleCoin(CoinEffect heads, CoinEffect tails)
        {
            Heads = heads;
            Tails = tails;
        }
    }

    public readonly struct TossResult
    {
        public readonly int Slot;
        public readonly bool Heads;
        public readonly CoinEffect Effect;
        public TossResult(int slot, BattleCoin coin, bool heads)
        {
            Slot = slot;
            Heads = heads;
            Effect = heads ? coin.Heads : coin.Tails;
        }
    }

    // Slots identify physical coins in this turn's hand, including the two matching coins.
    public sealed class CoinBattle
    {
        public const int MaxHealth = 10;
        public const int FirstEnemyHealth = 10;
        public const int HandSize = 3;
        public const int Picks = 2;

        private static readonly BattleCoin[] StartingCoins =
        {
            new BattleCoin(CoinEffect.Attack, CoinEffect.Guard),
            new BattleCoin(CoinEffect.Attack, CoinEffect.Guard),
            new BattleCoin(CoinEffect.Attack, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Drain)
        };
        private static readonly int[] IntentCycle = { 2, 4, 0 };
        private readonly BattleCoin[] hand = new BattleCoin[HandSize];
        private readonly BattleCoin[] wallet;
        private readonly HashSet<Relic> relics;
        private TossResult? previousLanding;
        private int committedCount;
        private bool redWickSpent;
        private readonly bool elite;

        public CoinBattle() : this(new[] { Relic.TwinSeal }) { }

        public static List<BattleCoin> CreateStartingWallet() => new List<BattleCoin>(StartingCoins);

        public CoinBattle(IEnumerable<Relic> ownedRelics, int victories = 0, bool elite = false,
            List<BattleCoin> runWallet = null)
        {
            this.elite = elite;
            wallet = runWallet == null ? StartingCoins : runWallet.ToArray();
            relics = new HashSet<Relic>(ownedRelics);
            EnemyMaxHealth = FirstEnemyHealth + victories;
            EnemyHealth = EnemyMaxHealth;
        }

        public IReadOnlyList<BattleCoin> Hand => hand;
        public int Health { get; private set; } = MaxHealth;
        public int EnemyMaxHealth { get; }
        public int EnemyHealth { get; private set; }
        public int Guard { get; private set; }
        public int Turn { get; private set; }
        public int EnemyAttack
        {
            get
            {
                int attack = IntentCycle[(Turn - 1) % IntentCycle.Length];
                return elite && attack > 0 ? attack + 1 : attack;
            }
        }
        public bool Finished => Health == 0 || EnemyHealth == 0;

        public void Deal()
        {
            Turn++;
            var pool = (BattleCoin[])wallet.Clone();
            for (int slot = 0; slot < HandSize; slot++)
            {
                int pick = UnityEngine.Random.Range(slot, pool.Length);
                (pool[pick], pool[slot]) = (pool[slot], pool[pick]);
                hand[slot] = pool[slot];
            }
        }

        public TossResult[] Commit(IReadOnlyList<int> order)
        {
            var results = new TossResult[order.Count];
            committedCount = order.Count;
            previousLanding = null;
            for (int i = 0; i < results.Length; i++)
            {
                int slot = order[i];
                bool heads = UnityEngine.Random.Range(0, 2) == 0;
                results[i] = new TossResult(slot, hand[slot], heads);
            }
            return results;
        }

        public static int BasePower(CoinEffect effect) => effect == CoinEffect.Attack ? 3 : 2;

        public static string NameOf(CoinEffect effect) => effect switch
        {
            CoinEffect.Attack => "공격", CoinEffect.Guard => "방어",
            CoinEffect.Heal => "회복", CoinEffect.Drain => "흡혈",
            _ => throw new ArgumentOutOfRangeException(nameof(effect))
        };

        public string Apply(TossResult result)
        {
            int power = BasePower(result.Effect);
            var changes = new List<string>();
            if (relics.Contains(Relic.TwinSeal) && previousLanding?.Heads == true && result.Heads)
            {
                power++;
                changes.Add($"{Relic.TwinSeal.Name} +1");
            }
            if (relics.Contains(Relic.CounterNail) && previousLanding?.Effect == CoinEffect.Guard && result.Effect == CoinEffect.Attack)
            {
                power++;
                changes.Add($"{Relic.CounterNail.Name} 피해 +1");
            }
            if (relics.Contains(Relic.RedWick) && !redWickSpent && Health <= 4 && result.Effect == CoinEffect.Drain)
            {
                power += 2;
                redWickSpent = true;
                changes.Add($"{Relic.RedWick.Name} 흡혈 +2");
            }
            previousLanding = result;
            switch (result.Effect)
            {
                case CoinEffect.Attack:
                    changes.Add($"적 체력 −{HurtEnemy(power)}");
                    break;
                case CoinEffect.Guard:
                    Guard += power;
                    changes.Add($"방어도 +{power}");
                    break;
                case CoinEffect.Heal:
                    int gain = Heal(power);
                    changes.Add($"내 체력 +{gain}");
                    if (gain < power && relics.Contains(Relic.OverflowCup))
                    {
                        Guard++;
                        changes.Add($"{Relic.OverflowCup.Name} 방어도 +1");
                    }
                    break;
                case CoinEffect.Drain:
                    int damage = HurtEnemy(power);
                    changes.Add($"적 체력 −{damage} · 내 체력 +{Heal(damage)}");
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            if (committedCount == 1 && relics.Contains(Relic.ChangePurse))
            {
                Guard++;
                changes.Add($"{Relic.ChangePurse.Name} 방어도 +1");
            }
            return string.Join(" · ", changes);
        }

        public string TakeEnemyTurn()
        {
            int blocked = Mathf.Min(EnemyAttack, Guard);
            int lost = Mathf.Min(Health, EnemyAttack - blocked);
            Health -= lost;
            bool carryGuard = Guard > blocked && relics.Contains(Relic.FoldedShield);
            Guard = carryGuard ? 1 : 0;
            string action = EnemyAttack == 0 ? "금고지기가 쉬었다" : $"적 공격 {EnemyAttack} · 방어 {blocked} · 내 체력 −{lost}";
            return carryGuard ? $"{action} · {Relic.FoldedShield.Name} 다음 턴 방어도 1" : action;
        }

        private int HurtEnemy(int power)
        {
            int damage = Mathf.Min(power, EnemyHealth);
            EnemyHealth -= damage;
            return damage;
        }

        private int Heal(int power)
        {
            int gain = Mathf.Min(power, MaxHealth - Health);
            Health += gain;
            return gain;
        }
    }
}
