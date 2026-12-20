using System;
using System.Collections.Generic;
using System.Linq;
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

    public enum Landing { Heads, Tails, Standing }

    public readonly struct TossResult
    {
        public readonly int Slot;
        public readonly BattleCoin Coin;
        public readonly Landing Side;
        public bool Standing => Side == Landing.Standing;
        public bool HasFace(bool heads) => Standing || Side == (heads ? Landing.Heads : Landing.Tails);
        public bool HasEffect(CoinEffect effect) =>
            (HasFace(true) && Coin.Heads == effect) || (HasFace(false) && Coin.Tails == effect);

        public TossResult(int slot, BattleCoin coin, Landing side)
        {
            Slot = slot;
            Coin = coin;
            Side = side;
        }
    }

    // Slots identify physical coins in this turn's hand, including the two matching coins.
    public sealed class CoinBattle
    {
        public const int StartingHealth = 10;
        public const int FirstEnemyHealth = 10;
        public const int MaxEnemies = 4;
        public const int HandSize = 3;
        public const int Picks = 2;
        public const int StartingFate = 60;
        public const int FullFate = 100;
        public const int PeekCost = 40;
        public const int PairCost = 150;
        public const int PairMinimum = PairCost - FullFate;
        private const int FatePerCoin = 10;
        private const float BaseStandingChance = 1f;
        private const float BaseHeadsChance = 50f;

        private static readonly BattleCoin[] SharedCoins =
        {
            new BattleCoin(CoinEffect.Attack, CoinEffect.Guard),
            new BattleCoin(CoinEffect.Attack, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Heal),
            new BattleCoin(CoinEffect.Guard, CoinEffect.Drain)
        };
        private static readonly int[] IntentCycle = { 2, 4, 0 };
        public sealed class Enemy
        {
            public int Slot { get; }
            public int MaxHealth { get; }
            public int Health { get; private set; }
            public int Attack { get; private set; }

            internal Enemy(int slot, int health)
            {
                Slot = slot;
                Health = MaxHealth = health;
            }

            internal void PlanTurn(RoomKind room, int turn)
            {
                int attack = IntentCycle[(turn - 1) % IntentCycle.Length];
                Attack = room != RoomKind.Battle && attack > 0 ? attack + 1 : attack;
                if (room == RoomKind.Boss && attack == 4 && Health <= MaxHealth / 2) Attack = 6;
            }

            internal int Hurt(int power)
            {
                int damage = Mathf.Min(power, Health);
                Health -= damage;
                if (Health == 0) Attack = 0;
                return damage;
            }
        }

        private readonly Enemy[] enemies;
        private Enemy selectedEnemy;
        private readonly BattleCoin[] hand = new BattleCoin[HandSize];
        private readonly BattleCoin[] wallet;
        private TossResult? previousLanding;
        private int committedCount;
        private readonly RunCharacter character;
        private bool committed;
        private bool doubleUp;
        private bool betWon;
        public int PeekSlot { get; private set; } = -1;
        public bool PeekHeads { get; private set; }
        public bool CanPeek => character == RunCharacter.Trickster && Turn > 0 && !committed &&
            !Finished && PeekSlot < 0 && Fate >= PeekCost;
        public bool CanUseFate => Fate == FullFate || (character == RunCharacter.Debtor && Fate >= 0);
        public bool CanFixPair => character == RunCharacter.Debtor && Fate >= PairMinimum;
        private bool redWickSpent;
        private readonly RoomKind kind;
        private readonly Dictionary<Relic, int> relicCopies = new Dictionary<Relic, int>();

        public CoinBattle() : this(new[] { Relic.TwinSeal }) { }

        public static List<BattleCoin> CreateStartingWallet(RunCharacter character = null)
        {
            var coins = new List<BattleCoin> { (character ?? RunCharacter.Gambler).IronCoin };
            coins.AddRange(SharedCoins);
            return coins;
        }

        public CoinBattle(IEnumerable<Relic> ownedRelics, int victories = 0, bool elite = false,
            List<BattleCoin> runWallet = null, int maxHealth = StartingHealth, int? startingHealth = null,
            int startingFate = StartingFate, RunCharacter character = null)
            : this(ownedRelics, elite ? RoomKind.Elite : RoomKind.Battle, victories, runWallet, maxHealth, startingHealth, startingFate, character) { }

        public CoinBattle(IEnumerable<Relic> ownedRelics, RoomKind kind, int victories = 0,
            List<BattleCoin> runWallet = null, int maxHealth = StartingHealth, int? startingHealth = null,
            int startingFate = StartingFate, RunCharacter character = null)
        {
            this.kind = kind;
            this.character = character ?? RunCharacter.Gambler;
            wallet = (runWallet ?? CreateStartingWallet(this.character)).ToArray();
            foreach (Relic relic in ownedRelics) relicCopies[relic] = Copies(relic) + 1;
            MaxHealth = maxHealth;
            Health = startingHealth ?? MaxHealth;
            Fate = Mathf.Clamp(startingFate, this.character == RunCharacter.Debtor ? -FullFate : 0, FullFate);
            int bonusHealth = kind == RoomKind.Boss ? 6 : kind == RoomKind.Elite ? 3 : 0;
            int count = UnityEngine.Random.Range(1, MaxEnemies + 1);
            int firstSlot = count == 1 ? 3 : count == 2 ? 2 : 1;
            enemies = new Enemy[count];
            for (int i = 0; i < count; i++)
                enemies[i] = new Enemy(firstSlot + i, FirstEnemyHealth + victories + bonusHealth);
        }

        public IReadOnlyList<BattleCoin> Hand => hand;
        public int MaxHealth { get; }
        public int Health { get; private set; }
        public IReadOnlyList<Enemy> Enemies => enemies;
        // Slots are ordered from nearest to farthest. A defeated target falls back immediately.
        public Enemy Target => selectedEnemy != null && selectedEnemy.Health > 0
            ? selectedEnemy : Array.Find(enemies, enemy => enemy.Health > 0);
        public int EnemyMaxHealth => enemies.Sum(enemy => enemy.MaxHealth);
        public int EnemyHealth => enemies.Sum(enemy => enemy.Health);
        public int Guard { get; private set; }
        public int Fate { get; private set; }
        public int Turn { get; private set; }
        public int EnemyAttack => enemies.Sum(enemy => enemy.Attack);
        private int Copies(Relic relic) => relicCopies.TryGetValue(relic, out int count) ? count : 0;
        public bool Finished => Health == 0 || Target == null;

        public bool TrySelectTarget(int slot)
        {
            if (Turn == 0 || committed || Finished) return false;
            foreach (var enemy in enemies)
            {
                if (enemy.Slot != slot || enemy.Health == 0) continue;
                selectedEnemy = enemy;
                return true;
            }
            return false;
        }

        internal void ClearStage()
        {
            foreach (var enemy in enemies) enemy.Hurt(enemy.Health);
        }
        internal void FillFate() => Fate = FullFate;

        public void Deal()
        {
            Turn++;
            committed = false;
            PeekSlot = -1;
            foreach (var enemy in enemies)
                if (enemy.Health > 0) enemy.PlanTurn(kind, Turn);
            var pool = (BattleCoin[])wallet.Clone();
            for (int slot = 0; slot < HandSize; slot++)
            {
                int pick = UnityEngine.Random.Range(slot, pool.Length);
                (pool[pick], pool[slot]) = (pool[slot], pool[pick]);
                hand[slot] = pool[slot];
            }
        }

        public bool TryPeek(int slot)
        {
            if (!CanPeek || slot < 0 || slot >= hand.Length) return false;
            Fate -= PeekCost;
            PeekSlot = slot;
            PeekHeads = RollChance(GetHeadsChance(slot));
            return true;
        }

        public static int FateCost(int fixedCount) => fixedCount switch
        {
            0 => 0,
            1 => FullFate,
            2 => PairCost,
            _ => throw new ArgumentOutOfRangeException(nameof(fixedCount))
        };

        public int FateAfterToss(int count, int fixedCount)
        {
            // Peeking costs Fate immediately, but the peeked coin still charges on launch.
            int charge = (count - fixedCount) * FatePerCoin;
            return Mathf.Min(FullFate, Fate - FateCost(fixedCount) + charge);
        }

        // Resolve each percentage at roll time so slot, relic and character modifiers can differ.
        private float GetStandingChance(int slot) => BaseStandingChance;
        private float GetHeadsChance(int slot) => BaseHeadsChance;

        private static bool RollChance(float percent)
        {
            // One step is 0.01 percentage points. The integer upper bound is exclusive.
            int threshold = Mathf.RoundToInt(Mathf.Clamp(percent, 0f, 100f) * 100f);
            return UnityEngine.Random.Range(0, 10000) < threshold;
        }

        public TossResult[] Commit(IReadOnlyList<int> order, IReadOnlyDictionary<int, bool> fateFaces = null,
            bool bet = false, bool standFirst = false)
        {
            if (Turn == 0 || committed || Finished || order.Count > Picks ||
                (order.Count == 2 && order[0] == order[1]))
                throw new InvalidOperationException("이번 턴의 투척 선택을 확인하세요.");
            bool includesPeek = PeekSlot < 0;
            int fixedCount = fateFaces?.Count ?? 0;
            int selectedFixed = 0;
            foreach (int slot in order)
            {
                if (slot < 0 || slot >= HandSize) throw new ArgumentOutOfRangeException(nameof(order));
                if (slot == PeekSlot) includesPeek = true;
                else if (fateFaces != null && fateFaces.ContainsKey(slot)) selectedFixed++;
            }
            if (!includesPeek || selectedFixed != fixedCount ||
                (fixedCount == 1 && !CanUseFate) || (fixedCount == 2 && !CanFixPair))
                throw new InvalidOperationException("미리 본 동전이나 운명 선택을 확인하세요.");
            if (bet && (character != RunCharacter.Gambler || order.Count != 2 || fixedCount > 0))
                throw new InvalidOperationException("더블 업에는 운명을 쓰지 않은 동전 두 개가 필요합니다.");

            committed = true;
            var results = new TossResult[order.Count];
            committedCount = order.Count;
            previousLanding = null;
            for (int i = 0; i < results.Length; i++)
            {
                int slot = order[i];
                Landing side;
                if (fateFaces != null && fateFaces.TryGetValue(slot, out bool heads))
                    side = heads ? Landing.Heads : Landing.Tails;
                else if (slot == PeekSlot)
                    side = PeekHeads ? Landing.Heads : Landing.Tails;
                else if (standFirst && i == 0)
                    side = Landing.Standing;
                else if (RollChance(GetStandingChance(slot)))
                    side = Landing.Standing;
                else
                    side = RollChance(GetHeadsChance(slot)) ? Landing.Heads : Landing.Tails;
                results[i] = new TossResult(slot, hand[slot], side);
            }
            doubleUp = bet;
            betWon = bet && (results[0].Standing || results[1].Standing || results[0].Side == results[1].Side);
            // All selected coins launch together, even if combat ends on the first landing.
            Fate = FateAfterToss(order.Count, fixedCount);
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
            // A lost bet cancels both symbols and all landing triggers. Charging already happened.
            if (doubleUp && !betWon) return "더블 업 실패 · 효과 없음";
            var changes = new List<string>();
            if (doubleUp) changes.Add("더블 업 성공 · 기본 ×2");
            // Both faces compare against the preceding coin, never against each other.
            if (result.HasFace(true)) ApplyFace(result.Coin, true, changes);
            if (result.HasFace(false)) ApplyFace(result.Coin, false, changes);
            previousLanding = result;
            if (committedCount == 1 && Copies(Relic.ChangePurse) > 0)
            {
                Guard++;
                changes.Add($"{Relic.ChangePurse.Name} 방어도 +1");
            }
            return string.Join(" · ", changes);
        }

        private void ApplyFace(BattleCoin coin, bool heads, List<string> changes)
        {
            CoinEffect effect = heads ? coin.Heads : coin.Tails;
            int power = coin.PowerFor(effect) * (doubleUp ? 2 : 1);
            bool sameSide = previousLanding?.HasFace(heads) == true;
            bool oppositeSide = previousLanding?.HasFace(!heads) == true;
            bool sameSymbol = previousLanding?.HasEffect(effect) == true;
            if (sameSide && Copies(heads ? Relic.TwinSeal : Relic.TwinSeal.Reforged) > 0)
            {
                power++;
                changes.Add($"{Relic.TwinSeal.Name} +1");
            }
            int receipts = Copies(heads ? Relic.Receipt.Reforged : Relic.Receipt);
            if (sameSide && receipts > 0)
            {
                power += receipts;
                changes.Add($"{Relic.Receipt.Name} +{receipts}");
            }
            int gloves = Copies(heads ? Relic.WhiteGlove.Reforged : Relic.WhiteGlove);
            if (oppositeSide && previousLanding?.HasEffect(CoinEffect.Attack) == true && gloves > 0)
            {
                power += 2 * gloves;
                changes.Add($"{Relic.WhiteGlove.Name} +{2 * gloves}");
            }
            if (Copies(Relic.CounterNail) > 0 && previousLanding?.HasEffect(CoinEffect.Guard) == true && effect == CoinEffect.Attack)
            {
                power++;
                changes.Add($"{Relic.CounterNail.Name} 피해 +1");
            }
            if (Copies(Relic.RedWick) > 0 && !redWickSpent && Health <= 4 && effect == CoinEffect.Drain)
            {
                power += 2;
                redWickSpent = true;
                changes.Add($"{Relic.RedWick.Name} 흡혈 +2");
            }
            ApplySymbol(effect, power, changes, allowOverflow: true);
            int thimbles = Copies(heads ? Relic.Thimble.Reforged : Relic.Thimble);
            if (sameSide && thimbles > 0)
                changes.Add($"{Relic.Thimble.Name} · 적 체력 −{HurtEnemy(2 * thimbles)}");
            int goblets = Copies(heads ? Relic.Goblet.Reforged : Relic.Goblet);
            if (sameSide && sameSymbol && goblets > 0)
                changes.Add($"{Relic.Goblet.Name} · 내 체력 +{Heal(2 * goblets)}");
            if (sameSymbol && oppositeSide)
            {
                for (int i = 0; i < Copies(Relic.Compass); i++)
                {
                    changes.Add(Relic.Compass.Name);
                    ApplySymbol(effect, 1, changes, allowOverflow: false);
                }
            }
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
            var actions = new List<string>();
            foreach (var enemy in enemies)
            {
                if (Health == 0) break;
                if (enemy.Health == 0) continue;
                actions.Add(ResolveEnemyAction(enemy, out _));
            }
            string carry = EndEnemyTurn();
            if (carry != null) actions.Add(carry);
            return string.Join("\n", actions);
        }

        internal string ResolveEnemyAction(Enemy enemy, out int damage)
        {
            int blocked = Mathf.Min(enemy.Attack, Guard);
            Guard -= blocked;
            damage = Mathf.Min(Health, enemy.Attack - blocked);
            Health -= damage;
            return enemy.Attack == 0 ? $"{enemy.Slot}번 금고지기 휴식"
                : $"{enemy.Slot}번 공격 {enemy.Attack} · 방어 {blocked} · 내 체력 −{damage}";
        }

        internal string EndEnemyTurn()
        {
            // Resolve leftover guard only after all living enemies have acted.
            bool carryGuard = Guard > 0 && Copies(Relic.FoldedShield) > 0;
            Guard = carryGuard ? 1 : 0;
            return carryGuard ? $"{Relic.FoldedShield.Name} 다음 턴 방어도 1" : null;
        }

        private int HurtEnemy(int power) => Target?.Hurt(power) ?? 0;

        private int Heal(int power)
        {
            int gain = Mathf.Min(power, MaxHealth - Health);
            Health += gain;
            return gain;
        }
    }
}
