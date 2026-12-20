using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class FirstCombatScreen : MonoBehaviour
    {
        private enum Phase { SelectingCharacter, SelectingStarter, Map, Visiting, Choosing, ChoosingFace, Confirming, Resolving, Reward, Finished }

        [SerializeField] private bool useFixedMapSeed;
        [SerializeField] private int mapSeed;
        [FormerlySerializedAs("goldPerVictory")]
        [SerializeField, Min(1)] private int stakesPerVictory = 10;

        [Header("Sound Effects")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip coinFlipSound;
        [SerializeField] private AudioClip coinLandingSound;

        [Header("Coin Animation")]
        [SerializeField, Range(0f, 0.5f)] private float tossInterval = 0.2f;

        private readonly RunState run = new();
        private ExpeditionMap map => run.Map;
        private MapRoom CurrentRoom => run.CurrentRoom;
        private RunCharacter character => run.Character;
        private BattleFlow flow;
        private CoinBattle battle => flow?.Battle;
        private TurnSelection selection => flow.Selection;

        private RouteMapView mapView;
        private RunPopupView popup;
        private CheatPanelView cheats;
        private ChoicePanelView choices;
        private VictoryRewardView rewardView;
        private CoinTossAnimator tossAnimator;
        private bool popupOpen => popup != null && popup.IsOpen;
        private readonly List<CoinCard> cards = new List<CoinCard>();
        private VisualElement root, playerBar, hand, guardStatus;
        private Label turn, playerHp, guard, message, selectionCount;
        private Coroutine noticeTimer;
        private VisualElement battleView, confirmation, flightLayer;
        private VisualElement relicStrip;
        private Label mapInventory, battleInventory;
        private Label consequence;
        private Button action, standNext, confirm, cancel;
        private Button fateButton, headsButton, tailsButton, backButton;
        private VisualElement fateDialog, fateFill;
        private Label fateLabel, fateQuestion;
        private bool mapHackEnabled;
        private Font koreanFont;
        private Phase phase;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial Unicode MS" }, 32);
            if (koreanFont != null)
                root.style.unityFontDefinition = FontDefinition.FromFont(koreanFont);

            turn = root.Q<Label>("turn");
            playerHp = root.Q<Label>("player-hp");
            playerBar = root.Q("player-fill");
            guard = root.Q<Label>("guard");
            guardStatus = root.Q("guard-status");
            selectionCount = root.Q<Label>("selection-count");
            message = root.Q<Label>("message");
            popup = new RunPopupView(root, run.Log, SetPaused, AbandonRun);
            choices = new ChoicePanelView(root);
            RewardPage previousPage = rewardView?.Page ?? RewardPage.Overview;
            rewardView = new VictoryRewardView(run, choices, RefreshInventory, CompleteVictory);
            hand = root.Q("hand");
            battleView = root.Q("battle-view");
            BindStage();
            relicStrip = root.Q("relic-strip");
            mapInventory = root.Q<Label>("map-inventory");
            battleInventory = root.Q<Label>("battle-inventory");
            confirmation = root.Q("confirmation");
            flightLayer = root.Q("flight-layer");
            feedbackLayer = root.Q("feedback-layer");
            consequence = root.Q<Label>("consequence");
            confirm = root.Q<Button>("confirm");
            cancel = root.Q<Button>("cancel");
            action = root.Q<Button>("action");
            standNext = root.Q<Button>("stand-next");
            ability = root.Q<Button>("ability");
            ability.clicked += ToggleAbility;
            fateButton = root.Q<Button>("fate");
            fateLabel = root.Q<Label>("fate-label");
            fateFill = root.Q("fate-fill");
            fateDialog = root.Q("fate-dialog");
            fateQuestion = root.Q<Label>("fate-question");
            headsButton = root.Q<Button>("fate-heads");
            tailsButton = root.Q<Button>("fate-tails");
            backButton = root.Q<Button>("fate-back");
            fateButton.clicked += ToggleFate;
            headsButton.clicked += ChooseHeads;
            tailsButton.clicked += ChooseTails;
            backButton.clicked += CancelFace;
            cheats = new CheatPanelView(root, OpenCheats, ClearStage, FillFate, SetMapHack);
            tossAnimator = new CoinTossAnimator(cards, flightLayer, sfxSource, coinFlipSound,
                coinLandingSound, StartEdgeLight, () => popupOpen);
            action.clicked += OnAction;
            standNext.clicked += ToggleStand;
            confirm.clicked += ConfirmRoll;
            cancel.clicked += CancelRoll;
            hand.Clear();
            cards.Clear();
            coinTip = root.Q("coin-tip");
            hand.RegisterCallback<GeometryChangedEvent>(OnHandGeometryChanged);
            mapView = new RouteMapView(root, EnterRoom, AdvanceMap);
            mapView.SetRevealAll(mapHackEnabled);
            choices.Hide();
            root.Q("character-screen").style.display = DisplayStyle.None;
            if (map == null)
            {
                if (phase == Phase.SelectingStarter) ShowStarterRelics();
                else ShowCharacterSelection();
                return;
            }
            popup.SetToolsVisible(true);
            DrawCharacter();
            if (phase == Phase.Visiting) ShowSupportRoom();
            else if (phase == Phase.Map) ShowMap();
            else RestoreBattle(previousPage);
        }

        private void OnDisable()
        {
            ClearNotice();
            StopAllCoroutines();
            ResetCombatFeedback();
            popup?.Detach();
            cheats?.Detach();
            choices?.Hide();
            flightLayer?.Clear();
            UnbindStage();
            HideCoinTip();
            hand?.UnregisterCallback<GeometryChangedEvent>(OnHandGeometryChanged);
            mapView?.Detach();
            if (action != null) action.clicked -= OnAction;
            if (standNext != null) standNext.clicked -= ToggleStand;
            if (ability != null) ability.clicked -= ToggleAbility;
            if (fateButton != null) fateButton.clicked -= ToggleFate;
            if (headsButton != null) headsButton.clicked -= ChooseHeads;
            if (tailsButton != null) tailsButton.clicked -= ChooseTails;
            if (backButton != null) backButton.clicked -= CancelFace;
            if (confirm != null) confirm.clicked -= ConfirmRoll;
            if (cancel != null) cancel.clicked -= CancelRoll;
            if (koreanFont != null) Destroy(koreanFont);
        }

        private void SetPaused(bool paused)
        {
            if (paused) HideCoinTip();
            if (HasTraveler) travelerAnimator.speed = paused ? 0f : travelerSpeed;
        }

        private void AbandonRun()
        {
            StopAllCoroutines();
            SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        private void LogBattleEvent(string entry) => run.LogBattleEvent(battle.Turn, entry);

        private IEnumerator WaitBattleSeconds(float seconds)
        {
            while (seconds > 0f)
            {
                yield return null;
                if (!popupOpen) seconds -= Time.unscaledDeltaTime;
            }
        }

        private bool CanClearStage => phase == Phase.Visiting ||
            ((phase == Phase.Choosing || phase == Phase.Resolving) && !battle.Finished);

        private void OpenCheats()
        {
            HideCoinTip();
            cheats.Show(CanClearStage ? CurrentRoom : null, mapHackEnabled);
        }

        private void SetMapHack(bool enabled)
        {
            mapHackEnabled = enabled;
            mapView.SetRevealAll(enabled);
            cheats.Close();
        }

        private void FillFate()
        {
            if (!cheats.IsOpen) return;
            if (phase == Phase.Map || phase == Phase.Visiting || phase == Phase.Finished)
            {
                run.FillFate();
                DrawRunTotals();
            }
            if (phase == Phase.Choosing || phase == Phase.Resolving || phase == Phase.Finished)
            {
                battle.FillFate();
                if (phase == Phase.Choosing) UpdateSelection();
                else DrawFate();
            }
            cheats.Close();
        }

        private void ClearStage()
        {
            if (!cheats.IsOpen || !CanClearStage) return;
            cheats.Close();
            if (phase == Phase.Visiting)
            {
                AdvanceMap();
                return;
            }

            StopAllCoroutines();
            EndPaperMotion();
            ResetCombatFeedback();
            flightLayer.Clear();
            battle.ClearStage();
            DrawVitals();
            Finish();
        }

        private void ShowMap(string summary = "")
        {
            phase = Phase.Map;
            HideBattleView();
            confirmation.style.display = DisplayStyle.None;
            choices.Hide();
            bool cleared = CurrentRoom?.Floor == ExpeditionMap.Floors;
            string instruction = cleared ? $"{ExpeditionMap.Floors}층 돌파!" : CurrentRoom == null
                ? "아래의 1층 전투에서 출발하세요." : "금색으로 표시된 다음 층의 장소를 고르세요.";
            mapView.Show(map, run.Route, (summary + "  " + instruction).Trim(), cleared ? "다음 지도" : null);
        }

        private void EnterRoom(MapRoom room)
        {
            if (phase != Phase.Map || !run.TryEnter(room)) return;
            if (room.Kind == RoomKind.Event)
            {
                ShowMap($"{room.Floor}층 이벤트 방을 지나왔습니다.");
                return;
            }
            if (room.Kind == RoomKind.Shop) StockShop();
            if (room.IsSupport) ShowSupportRoom();
            else StartBattle();
        }

        private void ShowSupportRoom()
        {
            phase = Phase.Visiting;
            HideBattleView();
            if (CurrentRoom.Kind == RoomKind.Shrine)
            {
                ShowShrine();
                return;
            }
            if (CurrentRoom.Kind == RoomKind.Rest)
            {
                mapView.Hide();
                choices.Clear();
                choices.Title = $"{CurrentRoom.Floor}층 휴식";
                choices.Instruction = $"현재 체력 {run.Health} / {run.MaxHealth} · 하나를 고르세요.";
                choices.AddButton($"푹 쉬기 · 최대 체력의 40% 회복 → {run.RestHealth}/{run.MaxHealth}",
                    () => CompleteRest(false));
                choices.AddButton($"든든한 식사 · 현재·최대 체력 +{RunState.MealBonus} → " +
                    $"{run.Health + RunState.MealBonus}/{run.MaxHealth + RunState.MealBonus}",
                    () => CompleteRest(true));
                choices.Show();
                return;
            }
            ShowShop();
        }

        private void CompleteRest(bool meal)
        {
            if (phase != Phase.Visiting || CurrentRoom.Kind != RoomKind.Rest) return;
            run.Rest(meal);
            DrawRunTotals();
            ShowMap($"휴식 완료 · 체력 {run.Health}/{run.MaxHealth}");
        }

        private void AdvanceMap()
        {
            if (phase == Phase.Visiting) ShowMap();
            else if (phase == Phase.Map && CurrentRoom?.Floor == ExpeditionMap.Floors)
            {
                run.NextMap();
                ShowMap();
            }
        }

        private void PrepareBattleView()
        {
            ShowBattleView();
            fateDialog.style.display = DisplayStyle.None;
            choices.Hide();
            confirmation.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            flightLayer.Clear();
        }

        private void StartBattle()
        {
            ClearNotice();
            StopEdgeLights();
            flow = new BattleFlow(run);
            PrepareBattleView();
            BeginTurn();
            LogBattleEvent($"{character.Name} · {CurrentRoom.Title} 시작 · 적 {battle.Enemies.Count}마리 · 운명 {battle.Fate}%");
        }

        private void RestoreBattle(RewardPage previousPage)
        {
            // Rebuild visual elements without dealing or committing a second time.
            PrepareBattleView();
            BuildCoinHand();
            DrawVitals();
            if (phase == Phase.Choosing || phase == Phase.ChoosingFace || phase == Phase.Confirming)
            {
                UpdateSelection();
                if (phase == Phase.ChoosingFace) ShowFaceDialog(selection.DialogSlot);
                else if (phase == Phase.Confirming) ShowConfirmation();
                return;
            }

            LockRollControls();
            for (int i = 0; i < flow.AppliedCount; i++)
                tossAnimator.Reveal(flow.Results[i], i + 1);

            if (phase == Phase.Reward)
            {
                ShowEndState(true);
                battleView.SetEnabled(false);
                rewardView.Show(previousPage);
            }
            else if (phase == Phase.Finished) ShowEndState(false);
            else if (battle.Finished) Finish();
            else StartCoroutine(Resolve(flow.Results));
        }

        private void BeginTurn()
        {
            StopEdgeLights();
            flow.BeginTurn();
            phase = Phase.Choosing;
            BuildCoinHand();
            DrawVitals();
            UpdateSelection();
        }

        private void Toggle(int slot)
        {
            if (phase != Phase.Choosing) return;
            if (!selection.CanSelect(slot)) return;
            if (slot == battle.PeekSlot)
            {
                ShowNotice("미리 본 동전은 면과 선택이 고정됩니다.");
                return;
            }
            if (selection.PickingPeek)
            {
                PeekCoin(slot);
                return;
            }
            if (selection.PickingFate)
            {
                if (!selection.TryOpenFace(slot))
                {
                    ShowNotice("이미 면을 정한 동전입니다. 다른 동전을 고르세요.");
                    return;
                }
                ShowFaceDialog(slot);
                return;
            }
            selection.ToggleCoin(slot);
            UpdateSelection();
        }

        private void ShowFaceDialog(int slot)
        {
            ClearNotice();
            HideCoinTip();
            phase = Phase.ChoosingFace;
            BattleCoin coin = battle.Hand[slot];
            fateQuestion.text = $"{coin.Name} · 어느 면으로 굴릴까요?";
            if (character == RunCharacter.Debtor)
            {
                int fixedCount = selection.FixedCount + 1;
                int count = selection.IndexOf(slot) >= 0 ? selection.Count : selection.Count + 1;
                fateQuestion.text += $"\n{fixedCount}개 확정 · 총 {CoinBattle.FateCost(fixedCount)}% 소모" +
                    $"\n현재 선택대로 굴리면 운명 {battle.Fate}% → {battle.FateAfterToss(count, fixedCount)}%";
            }
            headsButton.text = FaceText(coin, true);
            tailsButton.text = FaceText(coin, false);
            battleView.SetEnabled(false);
            fateDialog.style.display = DisplayStyle.Flex;
            headsButton.Focus();
        }

        private void ToggleFate()
        {
            if (phase != Phase.Choosing || !selection.CanToggleFate) return;
            selection.ToggleFate();
            ClearNotice();
            UpdateSelection();
        }

        private void ChooseHeads() => CloseFaceDialog(true);
        private void ChooseTails() => CloseFaceDialog(false);
        private void CancelFace() => CloseFaceDialog(null);

        private void CloseFaceDialog(bool? heads)
        {
            if (phase != Phase.ChoosingFace) return;
            selection.ChooseFace(heads);
            phase = Phase.Choosing;
            fateDialog.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            UpdateSelection();
            cards[selection.DialogSlot].Button.Focus();
        }

        private void DrawFate()
        {
            fateFill.style.width = Length.Percent(Mathf.Abs(battle.Fate));
            fateButton.EnableInClassList("in-debt", battle.Fate < 0);
            fateLabel.text = selection.PickingFate && selection.FixedCount == 1 ? "추가 지정 취소"
                : selection.PickingFate || selection.FixedCount > 0 ? "운명 취소"
                : battle.Fate < 0 ? $"운명 {battle.Fate}%"
                : battle.Fate == CoinBattle.FullFate ? "운명 사용 · 100%"
                : battle.CanUseFate ? $"외상 · {battle.Fate}%" : $"운명 {battle.Fate}%";
            fateButton.SetEnabled(phase == Phase.Choosing && selection.CanToggleFate);
        }

        private void ToggleStand()
        {
            if (phase != Phase.Choosing || !standNext.enabledInHierarchy) return;
            selection.ToggleStand();
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            standNext.SetEnabled(selection.CanStand);
            standNext.EnableInClassList("armed", selection.StandFirst);
            for (int slot = 0; slot < cards.Count; slot++)
            {
                var card = cards[slot];
                int index = selection.IndexOf(slot);
                card.Button.EnableInClassList("selected", index >= 0);
                card.Button.EnableInClassList("unavailable", index < 0 && selection.Count == CoinBattle.Picks);
                bool peeked = slot == battle.PeekSlot;
                card.Button.EnableInClassList("peeked", peeked);
                card.Order.text = selection.StandFirst && index == 0 ? "1 · 세우기"
                    : peeked ? $"{index + 1} · 고정" : index < 0 ? "" : (index + 1).ToString();
                card.FixedFace = selection.FixedFace(slot);
                if (card.Model) card.Model.SetFate(card.FixedFace);
                else card.Disc.SetFate(card.FixedFace);
            }
            if (inspectedCoin >= 0) ShowCoinTip(inspectedCoin);
            DrawFate();
            selectionCount.style.visibility = Visibility.Visible;
            DrawAbility();
            action.text = selection.Betting ? "더블 업 굴리기" : "굴리기";
            action.SetEnabled(selection.CanRoll);
        }

        private void ShowNotice(string text)
        {
            ClearNotice();
            message.text = text;
            message.style.display = DisplayStyle.Flex;
            noticeTimer = StartCoroutine(HideNoticeAfterDelay());
        }

        private IEnumerator HideNoticeAfterDelay()
        {
            yield return WaitBattleSeconds(1.8f);
            message.style.display = DisplayStyle.None;
            noticeTimer = null;
        }

        private void ClearNotice()
        {
            if (noticeTimer != null) StopCoroutine(noticeTimer);
            noticeTimer = null;
            message.style.display = DisplayStyle.None;
        }

        private void OnAction()
        {
            if (phase == Phase.Finished) { StartBattle(); return; }
            if (phase != Phase.Choosing || !selection.CanRoll) return;
            if (selection.Count < CoinBattle.Picks) ShowConfirmation();
            else StartRoll();
        }

        private void ShowConfirmation()
        {
            HideCoinTip();
            phase = Phase.Confirming;
            consequence.text = selection.Count == 0
                ? "동전 효과 없이 적의 차례로 넘어갑니다."
                : "선택한 동전 한 개만 굴립니다.";
            battleView.SetEnabled(false);
            confirmation.style.display = DisplayStyle.Flex;
            cancel.Focus();
        }

        private void CancelRoll()
        {
            if (phase != Phase.Confirming) return;
            phase = Phase.Choosing;
            confirmation.style.display = DisplayStyle.None;
            battleView.SetEnabled(true);
            UpdateSelection();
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
            ClearNotice();
            HideCoinTip();
            phase = Phase.Resolving;
            int fixedCount = selection.FixedCount;
            int before = battle.Fate;
            flow.Commit();
            LockRollControls();
            if (character == RunCharacter.Debtor && (before < 0 || fixedCount > 0))
            {
                string reason = fixedCount == 0 ? "상환" : fixedCount == 2 ? "외상 · 두 개 확정"
                    : before < CoinBattle.FullFate ? "외상 · 한 개 확정" : "운명 사용";
                LogBattleEvent($"{reason} · 운명 {before}% → {battle.Fate}%");
            }
            if (flow.Results.Length == 0) LogBattleEvent("동전 없이 턴 넘김");
            StartCoroutine(Resolve(flow.Results));
        }

        private void LockRollControls()
        {
            action.SetEnabled(false);
            ability.SetEnabled(false);
            foreach (var card in cards) card.Button.SetEnabled(false);
            standNext.EnableInClassList("armed", selection.StandFirst);
            standNext.SetEnabled(false);
            selectionCount.text = selection.Betting ? "더블 업" : "";
            DrawFate();
        }

        private IEnumerator Resolve(TossResult[] results)
        {
            if (results.Length > 0)
            {
                if (flow.AppliedCount < results.Length)
                {
                    Coroutine flight = StartCoroutine(tossAnimator.Play(results, flow.AppliedCount,
                        tossInterval, () => battle.Finished));
                    yield return AnimateLandings(results);
                    yield return flight;
                }
                if (selection.Betting)
                {
                    selectionCount.text = $"더블 업 · {SideName(results[0])} / {SideName(results[1])}";
                }
                if (battle.Finished)
                {
                    if (CanPlayMotions)
                    {
                        TriggerTraveler("Victory", 1.4f);
                        yield return WaitForTurnEnd(1.52f);
                        SetTravelerSpeed(1f);
                    }
                    else yield return WaitForTurnEnd(1.8f);
                    Finish();
                    yield break;
                }
                yield return WaitBattleSeconds(.5f);
            }

            yield return PlayEnemyTurn();
            if (battle.Finished) { Finish(); yield break; }
            yield return WaitForTurnEnd(.3f);
            BeginTurn();
        }

        private IEnumerator AnimateLandings(TossResult[] results)
        {
            for (int next = flow.AppliedCount; next < results.Length; next++)
            {
                if (battle.Finished) yield break;
                while (next >= tossAnimator.Landed)
                    yield return null;
                yield return WaitBattleSeconds(next == 0 ? .35f : .25f);
                TossResult toss = results[next];
                int position = next + 1;
                // Both effects share one impact. Prefer a strike when either face deals damage.
                CoinEffect motion = toss.HasEffect(CoinEffect.Drain) ? CoinEffect.Drain
                    : toss.HasEffect(CoinEffect.Attack) ? CoinEffect.Attack
                    : toss.HasFace(true) ? toss.Coin.Heads : toss.Coin.Tails;
                yield return PlayCoinMotion(motion, battle.Target.Slot,
                    () => ApplyCoinEffect(toss, position));
                DrawEnemies();
            }
        }

        private static string SideName(TossResult toss) =>
            toss.Standing ? "세우기" : toss.Side == Landing.Heads ? "앞면" : "뒷면";

        private void ApplyCoinEffect(TossResult toss, int position)
        {
            string symbols = toss.Standing
                ? $"{CoinBattle.NameOf(toss.Coin.Heads)} + {CoinBattle.NameOf(toss.Coin.Tails)}"
                : CoinBattle.NameOf(toss.Side == Landing.Heads ? toss.Coin.Heads : toss.Coin.Tails);
            int health = battle.Health;
            int armor = battle.Guard;
            // A relic can hit a different enemy if the main strike defeats its target.
            var enemyHealth = new int[CoinBattle.MaxEnemies];
            foreach (var enemy in battle.Enemies) enemyHealth[enemy.Slot - 1] = enemy.Health;
            string change = flow.ApplyCoin(position - 1);
            ShowCoinChanges(health, armor, enemyHealth);
            string result = $"{position}번째 · {SideName(toss)} {symbols} · {change}";
            ShowNotice(position > 1 ? message.text + "\n" + result : result);
            LogBattleEvent($"{position}번째 동전 · {SideName(toss)} {symbols} → {change}");
            DrawVitals(keepDefeated: CanPlayMotions);
        }

        private void DrawVitals(bool keepDefeated = false)
        {
            turn.text = $"{CurrentRoom.Floor}층 {CurrentRoom.Title} · {battle.Turn}턴";
            playerHp.text = $"{battle.Health} / {battle.MaxHealth}";
            playerBar.style.width = Length.Percent(100f * battle.Health / battle.MaxHealth);
            guardStatus.style.display = battle.Guard > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            guard.text = battle.Guard.ToString();
            DrawEnemies(keepDefeated);
        }

        private void Finish()
        {
            cheats.Close();
            HideCoinTip();
            selection.Reset();
            bool won = battle.EnemyHealth == 0;
            phase = won ? Phase.Reward : Phase.Finished;
            ShowEndState(won);
            LogBattleEvent(turn.text);
            if (!won) return;

            run.BeginRewards(stakesPerVictory);
            DrawRunTotals();
            battleView.SetEnabled(false);
            rewardView.Show(RewardPage.Overview);
        }

        private void ShowEndState(bool won)
        {
            StopEdgeLights();
            standNext.SetEnabled(false);
            ability.SetEnabled(false);
            DrawFate();
            turn.text = won ? "승리" : "패배";
            DrawEnemies();
            selectionCount.style.visibility = Visibility.Hidden;
            ClearNotice();
            if (won) return;
            action.text = "다시 전투하기";
            action.SetEnabled(true);
        }

        private void RefreshInventory()
        {
            DrawInventory();
            DrawRunTotals();
        }

        private void DrawInventory()
        {
            relicStrip.Clear();
            foreach (Relic relic in run.OwnedRelics)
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
            string totals = $"판돈 {run.Stakes} · 지갑 {run.Wallet.Count}개";
            mapInventory.text = $"{character.Name} · 체력 {run.Health}/{run.MaxHealth} · 운명 {run.Fate}% · {totals}";
            battleInventory.text = totals;
        }

        private void CompleteVictory()
        {
            if (phase != Phase.Reward || rewardView.Page != RewardPage.Overview) return;
            string summary = $"전투 승리 · 판돈 +{run.Rewards.Stakes}";
            run.CompleteVictory(battle);
            DrawRunTotals();
            battleView.SetEnabled(true);
            ShowMap(summary);
        }
    }
}
