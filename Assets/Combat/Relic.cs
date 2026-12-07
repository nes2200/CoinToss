using System.Collections.Generic;

namespace CoinToss
{
    public sealed class Relic
    {
        public readonly string Name;
        public readonly string Description;
        public readonly string IconClass;

        private Relic(string name, string description, string iconClass)
        {
            Name = name;
            Description = description;
            IconClass = iconClass;
        }

        public static readonly Relic TwinSeal = new Relic("쌍인장",
            "같은 투척에서 앞면이 연달아 나오면 두 번째 앞면부터 효과량이 1 증가합니다.", "twin-seal");
        public static readonly Relic CounterNail = new Relic("맞받이 못",
            "같은 투척에서 방어 바로 다음에 공격이 나오면 그 공격의 피해가 1 증가합니다.", "counter-nail");
        public static readonly Relic ChangePurse = new Relic("잔돈 주머니",
            "동전을 정확히 한 개만 굴리면 착지할 때 방어도 1을 얻습니다.", "change-purse");
        public static readonly Relic OverflowCup = new Relic("넘침잔",
            "회복 면의 회복량이 최대 체력을 초과하면 방어도 1을 얻습니다.", "overflow-cup");
        public static readonly Relic FoldedShield = new Relic("접힌 방패",
            "적 행동 후 방어도가 남으면 다음 턴을 방어도 1로 시작합니다.", "folded-shield");
        public static readonly Relic RedWick = new Relic("붉은 심지",
            "전투당 한 번, 체력 4 이하에서 흡혈 면이 공개되면 흡혈 효과량이 2 증가합니다.", "red-wick");

        private static readonly Relic[] Rewards = { CounterNail, ChangePurse, OverflowCup, FoldedShield, RedWick };

        public static List<Relic> DrawVictoryRewards(ICollection<Relic> owned)
        {
            var pool = new List<Relic>(Rewards);
            pool.RemoveAll(owned.Contains);
            return VictoryRewards.DrawThree(pool);
        }
    }
}
