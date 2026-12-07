using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class FirstCombatScreen : MonoBehaviour
    {
        private enum Phase { Map, Visiting, Choosing, Confirming, Resolving, Reward, Finished }
        private enum RewardPage { Overview, Relics, Coins }

        [SerializeField] private bool useFixedMapSeed;
        [SerializeField] private int mapSeed;
        [SerializeField, Min(1)] private int goldPerVictory = 10;
        private ExpeditionMap map;
        private RouteMapView mapView;
        private readonly List<MapRoom> route = new List<MapRoom>();
        private MapRoom CurrentRoom => route.Count == 0 ? null : route[route.Count - 1];

        private sealed class CoinCard
        {
            public Button Button;
            public Label Order, Seal, Name, Heads, Tails;
        }

        private readonly List<int> order = new List<int>(CoinBattle.Picks);
        private readonly CoinCard[] cards = new CoinCard[CoinBattle.HandSize];
        private readonly List<Relic> ownedRelics = new List<Relic> { Relic.TwinSeal };
        private readonly List<BattleCoin> wallet = CoinBattle.CreateStartingWallet();
        private int gold;
        private VictoryRewards rewards;
        private RewardPage rewardPage;
        private int victories;
        private VisualElement root, playerBar, enemyBar, hand;
        private Label turn, playerHp, enemyHp, guard, intent, message, history;
        private VisualElement battleView, confirmation, flightLayer;
        private VisualElement relicStrip, rewardScreen, rewardOptions;
        private Label rewardHeading, rewardInstruction, mapInventory, battleInventory;
        private Label consequence;
        private Button action, confirm, cancel;
        private Font koreanFont;
        private Phase phase;
        private CoinBattle battle;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial Unicode MS" }, 32);
            if (koreanFont != null)
                root.style.unityFontDefinition = FontDefinition.FromFont(koreanFont);

            turn = root.Q<Label>("turn");
            playerHp = root.Q<Label>("player-hp");
            enemyHp = root.Q<Label>("enemy-hp");
            playerBar = root.Q("player-fill");
            enemyBar = root.Q("enemy-fill");
            guard = root.Q<Label>("guard");
            intent = root.Q<Label>("intent");
            message = root.Q<Label>("message");
            history = root.Q<Label>("history");
            hand = root.Q("hand");
            battleView = root.Q("battle-view");
            relicStrip = root.Q("relic-strip");
            rewardScreen = root.Q("reward-screen");
            rewardOptions = root.Q("reward-options");
            rewardHeading = root.Q<Label>("reward-heading");
            rewardInstruction = root.Q<Label>("reward-instruction");
            mapInventory = root.Q<Label>("map-inventory");
            battleInventory = root.Q<Label>("battle-inventory");
            confirmation = root.Q("confirmation");
            flightLayer = root.Q("flight-layer");
            consequence = root.Q<Label>("consequence");
            confirm = root.Q<Button>("confirm");
            cancel = root.Q<Button>("cancel");
            action = root.Q<Button>("action");
            action.clicked += OnAction;
            confirm.clicked += ConfirmRoll;
            cancel.clicked += CancelRoll;
            hand.Clear();
            for (int slot = 0; slot < cards.Length; slot++)
                cards[slot] = CreateCard(slot);
            DrawInventory();
            DrawRunTotals();
            mapView = new RouteMapView(root, EnterRoom, AdvanceMap);
            if (map == null) OpenNewMap(useFixedMapSeed ? mapSeed : System.Guid.NewGuid().GetHashCode());
            else if (phase == Phase.Visiting) ShowSupportRoom();
            else if (phase == Phase.Map) ShowMap();
            else if (phase == Phase.Reward)
            {
                mapView.Hide();
                battleView.style.display = DisplayStyle.Flex;
                ShowRewardPage(rewardPage);
            }
            else if (phase == Phase.Resolving && battle.Finished)
            {
                mapView.Hide();
                battleView.style.display = DisplayStyle.Flex;
                Finish();
            }
            else StartBattle();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            mapView?.Detach();
            if (action != null) action.clicked -= OnAction;
            if (confirm != null) confirm.clicked -= ConfirmRoll;
            if (cancel != null) cancel.clicked -= CancelRoll;
            if (koreanFont != null) Destroy(koreanFont);
        }

        private CoinCard CreateCard(int slot)
        {
            var card = new CoinCard { Button = new Button(() => Toggle(slot)) };
            card.Button.AddToClassList("coin-card");
            card.Order = AddLabel(card.Button, "order");
            card.Seal = AddLabel(card.Button, "seal");
            card.Name = AddLabel(card.Button, "coin-name");
            card.Heads = AddLabel(card.Button, "face");
            card.Tails = AddLabel(card.Button, "face");
            hand.Add(card.Button);
            return card;
        }

        private static Label AddLabel(VisualElement parent, string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        private void OpenNewMap(int seed)
        {
            map = ExpeditionMap.Generate(seed);
            route.Clear();
            ShowMap();
        }

        private void ShowMap(string summary = "")
        {
            phase = Phase.Map;
            battleView.style.display = DisplayStyle.None;
            confirmation.style.display = DisplayStyle.None;
            rewardScreen.style.display = DisplayStyle.None;
            bool cleared = CurrentRoom?.Floor == ExpeditionMap.Floors;
            string instruction = cleared ? "8층 돌파!" : CurrentRoom == null
                ? "아래의 1층 전투에서 출발하세요." : "금색으로 표시된 다음 층의 장소를 고르세요.";
            mapView.Show(map, route, (summary + "  " + instruction).Trim(), cleared ? "다음 지도" : null);
        }

        private void EnterRoom(MapRoom room)
        {
            if (phase != Phase.Map || !map.CanEnter(CurrentRoom, room)) return;
            route.Add(room);
            if (room.IsSupport) ShowSupportRoom();
            else StartBattle();
        }

        private void ShowSupportRoom()
        {
            phase = Phase.Visiting;
            battleView.style.display = DisplayStyle.None;
            mapView.Show(map, route, $"{CurrentRoom.Floor}층 {CurrentRoom.Title}에 도착했습니다.", "방문 완료");
        }

        private void AdvanceMap()
        {
            if (phase == Phase.Visiting) ShowMap();
            else if (phase == Phase.Map && CurrentRoom?.Floor == ExpeditionMap.Floors)
                OpenNewMap(new System.Random(map.Seed).Next());
        }

        private void StartBattle()
        {
            mapView.Hide();
            battleView.style.display = DisplayStyle.Flex;
            battle = new CoinBattle(ownedRelics, victories, CurrentRoom.Kind == RoomKind.Elite, wallet);
            rewardScreen.style.display = DisplayStyle.None;
            rewardOptions.Clear();
            confirmation.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            flightLayer.Clear();
            history.text = "";
            BeginTurn();
        }

        private void BeginTurn()
        {
            battle.Deal();
            phase = Phase.Choosing;
            order.Clear();
            for (int slot = 0; slot < cards.Length; slot++)
            {
                CoinCard card = cards[slot];
                BattleCoin coin = battle.Hand[slot];
                card.Button.RemoveFromClassList("revealed");
                card.Seal.text = "◆";
                card.Seal.style.visibility = Visibility.Visible;
                card.Name.text = coin.Name;
                card.Heads.RemoveFromClassList("landed");
                card.Tails.RemoveFromClassList("landed");
                card.Heads.text = FaceText("앞", coin.Heads);
                card.Tails.text = FaceText("뒤", coin.Tails);
            }
            DrawVitals();
            UpdateSelection();
        }

        private static string FaceText(string side, CoinEffect effect) =>
            $"{side}면   {CoinBattle.NameOf(effect)}  {CoinBattle.BasePower(effect)}";

        private void Toggle(int slot)
        {
            if (phase != Phase.Choosing) return;
            if (!order.Remove(slot) && order.Count < CoinBattle.Picks) order.Add(slot);
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            for (int slot = 0; slot < cards.Length; slot++)
            {
                CoinCard card = cards[slot];
                int index = order.IndexOf(slot);
                card.Button.EnableInClassList("selected", index >= 0);
                card.Button.SetEnabled(index >= 0 || order.Count < CoinBattle.Picks);
                card.Order.text = index >= 0 ? $"{index + 1}번째" : "";
            }
            message.text = order.Count == CoinBattle.Picks
                ? "선택한 동전을 다시 누르면 순서를 바꿀 수 있습니다."
                : "공개할 순서대로 최대 두 개를 고르세요.";
            action.text = $"동전 굴리기   {order.Count} / {CoinBattle.Picks}";
            action.SetEnabled(true);
        }

        private void OnAction()
        {
            if (phase == Phase.Finished) { StartBattle(); return; }
            if (phase != Phase.Choosing) return;
            if (order.Count < CoinBattle.Picks)
            {
                phase = Phase.Confirming;
                consequence.text = order.Count == 0
                    ? "동전 효과 없이 적의 차례로 넘어갑니다."
                    : "선택한 동전 한 개만 굴립니다.";
                battleView.SetEnabled(false);
                confirmation.style.display = DisplayStyle.Flex;
                cancel.Focus();
                return;
            }
            StartRoll();
        }

        private void CancelRoll()
        {
            if (phase != Phase.Confirming) return;
            phase = Phase.Choosing;
            confirmation.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            action.Focus();
        }

        private void ConfirmRoll()
        {
            if (phase != Phase.Confirming) return;
            confirmation.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            StartRoll();
        }

        private void StartRoll()
        {
            phase = Phase.Resolving;
            action.SetEnabled(false);
            foreach (var card in cards) card.Button.SetEnabled(false);
            StartCoroutine(Resolve(battle.Commit(order)));
        }

        private IEnumerator Resolve(TossResult[] results)
        {
            var lines = new List<string>();
            action.text = "진행 중";
            history.text = "";
            if (results.Length > 0)
            {
                yield return TossAndReveal(results, lines);
                yield return new WaitForSecondsRealtime(.55f);
                if (battle.Finished) { Finish(); yield break; }
            }
            else lines.Add("동전 없이 턴 넘김");

            message.text = "금고지기의 차례";
            string enemyResult = battle.TakeEnemyTurn();
            lines.Add(enemyResult);
            history.text = $"{battle.Turn}턴   " + string.Join("   /   ", lines);
            DrawVitals();
            if (battle.Finished) { Finish(); yield break; }
            yield return new WaitForSecondsRealtime(.85f);
            BeginTurn();
        }

        private IEnumerator TossAndReveal(TossResult[] results, List<string> lines)
        {
            var flying = new Label[results.Length];
            var starts = new Vector2[results.Length];
            for (int i = 0; i < results.Length; i++)
            {
                Label seal = cards[results[i].Slot].Seal;
                starts[i] = flightLayer.WorldToLocal(seal.worldBound.min);
                flying[i] = AddLabel(flightLayer, "seal");
                flying[i].AddToClassList("flying");
                flying[i].text = seal.text;
                flying[i].style.left = starts[i].x;
                flying[i].style.top = starts[i].y;
                seal.style.visibility = Visibility.Hidden;
            }

            message.text = "동전 투척";
            float elapsed = 0f;
            int landed = 0;
            while (landed < results.Length && !battle.Finished)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                for (int i = landed; i < results.Length && !battle.Finished; i++)
                {
                    // Launch together. Longer flights land later in the selected order.
                    float duration = .64f + .32f * i;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float height = Mathf.Clamp(starts[i].y - 8f, 0f, 110f + 20f * i);
                    flying[i].style.top = starts[i].y - 4f * height * t * (1f - t);
                    if (t < 1f) continue;
                    flying[i].RemoveFromHierarchy();
                    cards[results[i].Slot].Seal.style.visibility = Visibility.Visible;
                    Reveal(results[i], i + 1, lines);
                    landed++;
                }
            }
            flightLayer.Clear();
            for (int i = landed; i < results.Length; i++)
                cards[results[i].Slot].Seal.style.visibility = Visibility.Visible;
        }

        private void Reveal(TossResult toss, int position, List<string> lines)
        {
            CoinCard card = cards[toss.Slot];
            string side = toss.Heads ? "앞" : "뒤";
            card.Seal.text = side;
            card.Button.AddToClassList("revealed");
            (toss.Heads ? card.Heads : card.Tails).AddToClassList("landed");
            card.Order.text = $"{position}번째 공개";
            string change = battle.Apply(toss);
            message.text = $"{position}번째 동전 · {change}";
            lines.Add($"{position}. {side}면 {CoinBattle.NameOf(toss.Effect)} → {change}");
            history.text = string.Join("   /   ", lines);
            DrawVitals();
        }

        private void DrawVitals()
        {
            turn.text = $"{CurrentRoom.Floor}층 {CurrentRoom.Title} · {battle.Turn}턴";
            playerHp.text = $"{battle.Health} / {CoinBattle.MaxHealth}";
            enemyHp.text = $"{battle.EnemyHealth} / {battle.EnemyMaxHealth}";
            playerBar.style.width = Length.Percent(100f * battle.Health / CoinBattle.MaxHealth);
            enemyBar.style.width = Length.Percent(100f * battle.EnemyHealth / battle.EnemyMaxHealth);
            guard.text = $"방어도   {battle.Guard}";
            intent.text = battle.EnemyAttack == 0 ? "예고   휴식" : $"예고   {(battle.EnemyAttack >= 4 ? "강공격" : "공격")} {battle.EnemyAttack}";
        }

        private void Finish()
        {
            phase = Phase.Finished;
            bool won = battle.EnemyHealth == 0;
            turn.text = won ? "승리" : "패배";
            intent.text = "전투 종료";
            message.text = won ? "금고지기를 쓰러뜨렸습니다." : "체력이 모두 소진됐습니다.";
            if (won)
            {
                if (rewards == null)
                {
                    rewards = new VictoryRewards(Mathf.Max(1, goldPerVictory), ownedRelics);
                    gold += rewards.Gold;
                    DrawRunTotals();
                }
                phase = Phase.Reward;
                ShowRewardPage(RewardPage.Overview);
                return;
            }
            action.text = "다시 전투하기";
            action.SetEnabled(true);
        }

        private static void AddRelicIcon(VisualElement parent, Relic relic)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("relic-icon");
            icon.AddToClassList(relic.IconClass);
            parent.Add(icon);
        }

        private static void AddRelicText(VisualElement parent, Relic relic, string layoutClass)
        {
            var copy = new VisualElement { pickingMode = PickingMode.Ignore };
            copy.AddToClassList(layoutClass);
            AddLabel(copy, "relic-title").text = relic.Name;
            AddLabel(copy, "relic-description").text = relic.Description;
            parent.Add(copy);
        }

        private void DrawInventory()
        {
            relicStrip.Clear();
            foreach (Relic relic in ownedRelics)
            {
                var slot = new VisualElement { focusable = true, tabIndex = 0 };
                slot.AddToClassList("relic-slot");
                AddRelicIcon(slot, relic);
                AddRelicText(slot, relic, "relic-tip");
                relicStrip.Add(slot);
            }
        }

        private void DrawRunTotals()
        {
            string totals = $"금화 {gold} · 지갑 {wallet.Count}개";
            mapInventory.text = totals;
            battleInventory.text = totals;
        }

        private void ShowRewardPage(RewardPage page)
        {
            if (phase != Phase.Reward || rewards == null) return;
            rewardPage = page;
            battleView.SetEnabled(false);
            rewardOptions.Clear();
            switch (page)
            {
                case RewardPage.Overview:
                    rewardHeading.text = "승리 보상";
                    rewardInstruction.text = $"금화 +{rewards.Gold} 지급 완료 · 보유 금화 {gold}";
                    if (rewards.Relics.Count > 0)
                    {
                        var relic = rewards.TakenRelic;
                        var button = AddRewardButton(relic == null ? "유물 고르기" : $"획득한 유물 · {relic.Name}",
                            () => ShowRewardPage(RewardPage.Relics));
                        button.SetEnabled(relic == null);
                    }
                    if (rewards.Coins.Count > 0)
                    {
                        var coin = rewards.TakenCoin;
                        var button = AddRewardButton(coin.HasValue ? $"획득한 동전 · {coin.Value.Name}" : "동전 고르기",
                            () => ShowRewardPage(RewardPage.Coins));
                        button.SetEnabled(!coin.HasValue);
                    }
                    AddRewardButton("지도로 돌아가기", CompleteVictory, "cancel");
                    break;
                case RewardPage.Relics:
                    rewardHeading.text = "유물 고르기";
                    rewardInstruction.text = "유물 하나를 고르거나 보상 목록으로 돌아가세요.";
                    foreach (Relic relic in rewards.Relics)
                    {
                        var button = AddRewardButton("", () => ClaimReward(relic));
                        AddRelicIcon(button, relic);
                        AddRelicText(button, relic, "reward-copy");
                    }
                    AddRewardButton("선택하지 않음", BackToRewards, "cancel");
                    break;
                case RewardPage.Coins:
                    rewardHeading.text = "동전 고르기";
                    rewardInstruction.text = $"현재 지갑 {wallet.Count}개 · 받을 동전 하나를 고르세요.";
                    foreach (BattleCoin coin in rewards.Coins)
                    {
                        string faces = $"{FaceText("앞", coin.Heads)}     /     {FaceText("뒤", coin.Tails)}";
                        AddRewardButton(faces, () => ClaimCoin(coin));
                    }
                    AddRewardButton("선택하지 않음", BackToRewards, "cancel");
                    break;
            }
            rewardScreen.style.display = DisplayStyle.Flex;
            foreach (var element in rewardOptions.Children())
            {
                if (!element.enabledInHierarchy) continue;
                element.Focus();
                break;
            }
        }

        private Button AddRewardButton(string title, System.Action onClick, string styleClass = "reward-choice")
        {
            var button = new Button(onClick) { text = title };
            button.AddToClassList(styleClass);
            rewardOptions.Add(button);
            return button;
        }

        private void BackToRewards() => ShowRewardPage(RewardPage.Overview);

        private void ClaimReward(Relic relic)
        {
            if (phase != Phase.Reward || rewardPage != RewardPage.Relics || !rewards.Take(relic)) return;
            ownedRelics.Add(relic);
            DrawInventory();
            BackToRewards();
        }

        private void ClaimCoin(BattleCoin coin)
        {
            if (phase != Phase.Reward || rewardPage != RewardPage.Coins || !rewards.Take(coin)) return;
            wallet.Add(coin);
            DrawRunTotals();
            BackToRewards();
        }

        private void CompleteVictory()
        {
            if (phase != Phase.Reward || rewardPage != RewardPage.Overview) return;
            string summary = $"전투 승리 · 금화 +{rewards.Gold}";
            rewards = null;
            victories++;
            battleView.SetEnabled(true);
            ShowMap(summary);
        }
    }
}
