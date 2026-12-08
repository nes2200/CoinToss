using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoinToss
{
    public enum CoinEffect { Attack, Guard, Heal, Drain }
    public enum CoinGrade { Copper, Iron, Silver, Gold, Platinum }

    public readonly struct BattleCoin
    {
        public readonly CoinEffect Heads;
        public readonly CoinEffect Tails;
        public readonly bool IsUpgraded;
        public readonly CoinGrade Grade;
        public string GradeName => Grade switch
        {
            CoinGrade.Copper => "구리",
            CoinGrade.Iron => "철",
            CoinGrade.Silver => "은",
            CoinGrade.Gold => "금",
            CoinGrade.Platinum => "백금",
            _ => throw new ArgumentOutOfRangeException()
        };
        public string Name => $"[{GradeName}] {CoinBattle.NameOf(Heads)} / {CoinBattle.NameOf(Tails)}";
        public int BasePower => 2 + (int)Grade;
        public int PowerFor(CoinEffect effect) => effect == CoinEffect.Drain ? BasePower - 1 : BasePower;
        public bool CanUpgrade => !IsUpgraded && Grade < CoinGrade.Platinum;

        public BattleCoin(CoinEffect heads, CoinEffect tails, bool isUpgraded = false, CoinGrade grade = CoinGrade.Copper)
        {
            Heads = heads;
            Tails = tails;
            IsUpgraded = isUpgraded;
            Grade = grade;
        }

        public BattleCoin Upgrade() => CanUpgrade
            ? new BattleCoin(Heads, Tails, true, Grade + 1)
            : this;
    }

    public readonly struct TossResult
    {
        public readonly int Slot;
        public readonly bool Heads;
        public readonly CoinEffect Effect;
        public readonly int Power;
        public TossResult(int slot, BattleCoin coin, bool heads)
        {
            Slot = slot;
            Heads = heads;
            Effect = heads ? coin.Heads : coin.Tails;
            Power = coin.PowerFor(Effect);
        }
    }

    // Slots identify physical coins in this turn's hand, including the two matching coins.
    public sealed class CoinBattle
    {
        public const int StartingHealth = 10;
        public const int FirstEnemyHealth = 10;
        public const int HandSize = 3;
        public const int Picks = 2;
        public const int StartingFate = 60;
        public const int FullFate = 100;
        private const int FatePerCoin = 10;

        private static readonly BattleCoin[] StartingCoins =
        {
            new BattleCoin(CoinEffect.Attack, CoinEffect.Guard, grade: CoinGrade.Iron),
            new BattleCoin(CoinEffect.Attack, CoinEffect.Guard),
            new BattleCoin(CoinEffect.Attack, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Drain)
        };
        private static readonly int[] IntentCycle = { 2, 4, 0 };
        private readonly BattleCoin[] hand = new BattleCoin[HandSize];
        private readonly BattleCoin[] wallet;
        private TossResult? previousLanding;
        private int committedCount;
        private bool redWickSpent;
        private readonly RoomKind kind;
        private readonly Dictionary<Relic, int> relicCopies = new Dictionary<Relic, int>();

        public CoinBattle() : this(new[] { Relic.TwinSeal }) { }

        public static List<BattleCoin> CreateStartingWallet() => new List<BattleCoin>(StartingCoins);

        public CoinBattle(IEnumerable<Relic> ownedRelics, int victories = 0, bool elite = false,
            List<BattleCoin> runWallet = null, int maxHealth = StartingHealth, int? startingHealth = null,
            int startingFate = StartingFate)
            : this(ownedRelics, elite ? RoomKind.Elite : RoomKind.Battle, victories, runWallet, maxHealth, startingHealth, startingFate) { }

        public CoinBattle(IEnumerable<Relic> ownedRelics, RoomKind kind, int victories = 0,
            List<BattleCoin> runWallet = null, int maxHealth = StartingHealth, int? startingHealth = null,
            int startingFate = StartingFate)
        {
            this.kind = kind;
            wallet = runWallet == null ? StartingCoins : runWallet.ToArray();
            foreach (Relic relic in ownedRelics) relicCopies[relic] = Copies(relic) + 1;
            MaxHealth = maxHealth;
            Health = startingHealth ?? MaxHealth;
            Fate = Mathf.Clamp(startingFate, 0, FullFate);
            int bonusHealth = kind == RoomKind.Boss ? 6 : kind == RoomKind.Elite ? 3 : 0;
            EnemyMaxHealth = FirstEnemyHealth + victories + bonusHealth;
            EnemyHealth = EnemyMaxHealth;
        }

        public IReadOnlyList<BattleCoin> Hand => hand;
        public int MaxHealth { get; }
        public int Health { get; private set; }
        public int EnemyMaxHealth { get; }
        public int EnemyHealth { get; private set; }
        public int Guard { get; private set; }
        public int Fate { get; private set; }
        public int Turn { get; private set; }
        public int EnemyAttack { get; private set; }
        private int Copies(Relic relic) => relicCopies.TryGetValue(relic, out int count) ? count : 0;
        public bool Finished => Health == 0 || EnemyHealth == 0;

        internal void ClearStage() => EnemyHealth = 0;
        internal void FillFate() => Fate = FullFate;

        public void Deal()
        {
            Turn++;
            int attack = IntentCycle[(Turn - 1) % IntentCycle.Length];
            EnemyAttack = kind != RoomKind.Battle && attack > 0 ? attack + 1 : attack;
            if (kind == RoomKind.Boss && attack == 4 && EnemyHealth <= EnemyMaxHealth / 2) EnemyAttack = 6;
            var pool = (BattleCoin[])wallet.Clone();
            for (int slot = 0; slot < HandSize; slot++)
            {
                int pick = UnityEngine.Random.Range(slot, pool.Length);
                (pool[pick], pool[slot]) = (pool[slot], pool[pick]);
                hand[slot] = pool[slot];
            }
        }

        public TossResult[] Commit(IReadOnlyList<int> order, int fateSlot = -1, bool fateHeads = false)
        {
            var results = new TossResult[order.Count];
            committedCount = order.Count;
            previousLanding = null;
            int chargingCoins = order.Count;
            for (int i = 0; i < results.Length; i++)
            {
                int slot = order[i];
                bool useFate = Fate == FullFate && slot == fateSlot;
                bool heads = useFate ? fateHeads : UnityEngine.Random.Range(0, 2) == 0;
                if (useFate)
                {
                    Fate = 0;
                    chargingCoins--;
                }
                results[i] = new TossResult(slot, hand[slot], heads);
            }
            // All selected coins launch together, even if combat ends on the first landing.
            Fate = Mathf.Min(FullFate, Fate + chargingCoins * FatePerCoin);
            return results;
        }

        public static string NameOf(CoinEffect effect) => effect switch
        {
            CoinEffect.Attack => "공격", CoinEffect.Guard => "방어",
            CoinEffect.Heal => "회복", CoinEffect.Drain => "흡혈",
            _ => throw new ArgumentOutOfRangeException(nameof(effect))
        };

        public string Apply(TossResult result)
        {
            int power = result.Power;
            var changes = new List<string>();
            if (previousLanding?.Heads == result.Heads &&
                Copies(result.Heads ? Relic.TwinSeal : Relic.TwinSeal.Reforged) > 0)
            {
                power++;
                changes.Add($"{Relic.TwinSeal.Name} +1");
            }
            bool sameSide = previousLanding?.Heads == result.Heads;
            bool sameSymbol = previousLanding?.Effect == result.Effect;
            int receipts = Copies(result.Heads ? Relic.Receipt.Reforged : Relic.Receipt);
            if (sameSide && receipts > 0)
            {
                power += receipts;
                changes.Add($"{Relic.Receipt.Name} +{receipts}");
            }
            int gloves = Copies(result.Heads ? Relic.WhiteGlove.Reforged : Relic.WhiteGlove);
            if (!sameSide && previousLanding?.Effect == CoinEffect.Attack && gloves > 0)
            {
                power += 2 * gloves;
                changes.Add($"{Relic.WhiteGlove.Name} +{2 * gloves}");
            }
            if (Copies(Relic.CounterNail) > 0 && previousLanding?.Effect == CoinEffect.Guard && result.Effect == CoinEffect.Attack)
            {
                power++;
                changes.Add($"{Relic.CounterNail.Name} 피해 +1");
            }
            if (Copies(Relic.RedWick) > 0 && !redWickSpent && Health <= 4 && result.Effect == CoinEffect.Drain)
            {
                power += 2;
                redWickSpent = true;
                changes.Add($"{Relic.RedWick.Name} 흡혈 +2");
            }
            ApplySymbol(result.Effect, power, changes, allowOverflow: true);
            int thimbles = Copies(result.Heads ? Relic.Thimble.Reforged : Relic.Thimble);
            if (sameSide && thimbles > 0)
                changes.Add($"{Relic.Thimble.Name} · 적 체력 −{HurtEnemy(2 * thimbles)}");
            int goblets = Copies(result.Heads ? Relic.Goblet.Reforged : Relic.Goblet);
            if (sameSide && sameSymbol && goblets > 0)
                changes.Add($"{Relic.Goblet.Name} · 내 체력 +{Heal(2 * goblets)}");
            if (sameSymbol && !sameSide)
            {
                for (int i = 0; i < Copies(Relic.Compass); i++)
                {
                    changes.Add(Relic.Compass.Name);
                    ApplySymbol(result.Effect, 1, changes, allowOverflow: false);
                }
            }
            previousLanding = result;
            if (committedCount == 1 && Copies(Relic.ChangePurse) > 0)
            {
                Guard++;
                changes.Add($"{Relic.ChangePurse.Name} 방어도 +1");
            }
            return string.Join(" · ", changes);
        }

        private void ApplySymbol(CoinEffect effect, int power, List<string> changes, bool allowOverflow)
        {
            switch (effect)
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
                    if (allowOverflow && gain < power && Copies(Relic.OverflowCup) > 0)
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
        }

        public string TakeEnemyTurn()
        {
            int blocked = Mathf.Min(EnemyAttack, Guard);
            int lost = Mathf.Min(Health, EnemyAttack - blocked);
            Health -= lost;
            bool carryGuard = Guard > blocked && Copies(Relic.FoldedShield) > 0;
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
