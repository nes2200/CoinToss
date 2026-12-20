using System.Collections.Generic;

namespace CoinToss
{
    public sealed class Relic
    {
        public readonly string Name;
        public readonly string Description;
        public readonly string IconClass;
        public readonly ItemGrade Grade;
        public Relic Reforged { get; private set; }
        public string DisplayName => Grade.Prefix() + Name;

        private Relic(string name, string description, string iconClass, ItemGrade grade = ItemGrade.Normal)
        {
            Name = name;
            Description = description;
            IconClass = iconClass;
            Grade = grade;
        }

        private static Relic FacePair(string name, string text, string icon, ItemGrade grade, bool startsHeads)
        {
            var heads = new Relic(name, text.Replace("{면}", "앞면"), icon, grade);
            var tails = new Relic(name, text.Replace("{면}", "뒷면"), icon, grade);
            heads.Reforged = tails;
            tails.Reforged = heads;
            return startsHeads ? heads : tails;
        }

        public static readonly Relic TwinSeal = FacePair("쌍인장",
            "같은 투척에서 {면}이 연달아 나오면 두 번째 {면}부터 효과량이 1 증가합니다.", "twin-seal", ItemGrade.Normal, true);
        public static readonly Relic Receipt = FacePair("먹지 영수증",
            "두 동전이 모두 {면}이면 두 번째 동전의 효과량이 1 증가합니다.", "change-purse", ItemGrade.Rare, false);
        public static readonly Relic Thimble = FacePair("추심원의 골무",
            "두 동전이 모두 {면}이면 두 번째 효과 적용 후 적에게 피해 2를 줍니다.", "counter-nail", ItemGrade.Rare, false);
        public static readonly Relic WhiteGlove = FacePair("장의사의 흰 장갑",
            "{면} 공격 바로 다음에 반대 면이 나오면 두 번째 동전의 효과량이 2 증가합니다.", "folded-shield", ItemGrade.Rare, true);
        public static readonly Relic Goblet = FacePair("쌍둥이의 술잔",
            "두 동전이 모두 {면}이고 문양도 같으면 체력을 2 회복합니다.", "overflow-cup", ItemGrade.Boss, false);
        public static readonly Relic Compass = new Relic("바늘 빠진 나침반",
            "두 동전의 면이 서로 다르고 문양이 같으면 두 번째 문양을 효과량 1로 다시 적용합니다. 추가 효과는 유물을 발동시키지 않습니다.",
            "twin-seal", ItemGrade.Boss);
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

        public static List<Relic> DrawOffers(ICollection<Relic> owned, int count)
        {
            var pool = new List<Relic>(Rewards);
            pool.RemoveAll(owned.Contains);
            return VictoryRewards.DrawOffers(pool, count);
        }
    }
}
