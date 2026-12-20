namespace CoinToss
{
    // Shared definitions only. Health, debt and the wallet belong to the current run.
    public sealed class RunCharacter
    {
        public static readonly RunCharacter Traveler = new RunCharacter(
            "여행자", "기본 캐릭터", "travel-bag",
            "집으로 돌아갈 뱃삯까지 잃고 부두에서 마지막 판에 앉았다.",
            "전투 고유 능력 없이 시작합니다. 체력이 높고, 출발할 때 일반 유물 세 개 중 하나를 고릅니다.",
            "배가 떠날 때까지 한 시간. 부두 끝에서 동전 구르는 소리가 났다.",
            12, CoinBattle.StartingFate, null, CoinEffect.Attack, CoinEffect.Guard);

        public static readonly RunCharacter Gambler = new RunCharacter(
            "도박꾼", "더블 업", "dice",
            "집까지 걸고도 마지막 한 판을 청했다.",
            "동전 두 개에 베팅합니다. 같은 면이면 두 동전의 기본 효과가 2배, 다른 면이면 둘 다 무효입니다. 운명과 함께 쓸 수 없습니다.",
            "되찾은 집 열쇠를 쥐자, 신이 물었다. “두 채로 만들어 줄까?”",
            CoinBattle.StartingHealth, CoinBattle.StartingFate, Relic.TwinSeal,
            CoinEffect.Attack, CoinEffect.Guard);

        public static readonly RunCharacter Trickster = new RunCharacter(
            "사기꾼", "밑장 빼기", "eye",
            "소매 속 동전 하나가 들통나 모든 판에서 쫓겨났다.",
            $"턴마다 한 번, 운명 {CoinBattle.PeekCost}%를 즉시 써서 동전 하나를 미리 봅니다. 그 면으로 반드시 던지며 운명은 평소처럼 충전됩니다.",
            "신이 소매를 걷었다. 내 이름이 새겨진 동전이 바닥에 떨어졌다.",
            9, 50, Relic.CounterNail, CoinEffect.Guard, CoinEffect.Attack);

        public static readonly RunCharacter Debtor = new RunCharacter(
            "빚쟁이", "외상", "note",
            "딸의 생일 선물을 전당포에 맡기고 차용증을 한 장 더 썼다.",
            $"운명 0%부터 한 개를 100%로, {CoinBattle.PairMinimum}%부터 두 개를 총 {CoinBattle.PairCost}%로 확정합니다. 빚은 다음 전투에도 남고, 다 갚아야 다시 쓸 수 있습니다.",
            "차용증 뒤에 딸의 글씨가 있었다. “선물은 됐으니까 집에 와.”",
            11, 40, Relic.OverflowCup, CoinEffect.Attack, CoinEffect.Heal);

        public readonly string Name, Ability, Icon, Story, Rules, BossLine;
        public readonly int Health, Fate;
        public readonly Relic StarterRelic; // The traveler chooses one before the map opens.
        public readonly BattleCoin IronCoin;

        private RunCharacter(string name, string ability, string icon, string story, string rules,
            string bossLine, int health, int fate, Relic starterRelic, CoinEffect heads, CoinEffect tails)
        {
            Name = name;
            Ability = ability;
            Icon = icon;
            Story = story;
            Rules = rules;
            BossLine = bossLine;
            Health = health;
            Fate = fate;
            StarterRelic = starterRelic;
            IronCoin = new BattleCoin(heads, tails, grade: CoinGrade.Iron);
        }
    }
}
