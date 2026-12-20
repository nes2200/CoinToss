using System.Collections.Generic;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private List<Relic> starterOffers;
        private Button ability;

        private void ShowCharacterSelection()
        {
            if (map != null) return;
            phase = Phase.SelectingCharacter;
            mapView.Hide();
            battleView.style.display = DisplayStyle.None;
            popup.SetToolsVisible(false);
            choices.Hide();
            root.Q("character-screen").style.display = DisplayStyle.Flex;
            var options = root.Q("character-options");
            options.Clear();
            foreach (var candidate in new[] { RunCharacter.Traveler, RunCharacter.Gambler, RunCharacter.Trickster, RunCharacter.Debtor })
            {
                var button = new Button(() => ChooseCharacter(candidate));
                bool available = candidate != RunCharacter.Gambler && candidate != RunCharacter.Debtor;
                button.SetEnabled(available);
                button.AddToClassList("character-choice");
                button.AddToClassList(candidate.Icon);
                var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
                emblem.AddToClassList("character-emblem");
                button.Add(emblem);
                var copy = new VisualElement { pickingMode = PickingMode.Ignore };
                copy.AddToClassList("character-copy");
                button.Add(copy);
                AddLabel(copy, "character-title").text = $"{candidate.Name}  ·  {(available ? candidate.Ability : "준비 중")}";
                AddLabel(copy, "character-story").text = candidate.Story;
                AddLabel(copy, "character-rules").text = candidate.Rules;
                string relicName = candidate.StarterRelic?.Name ?? "3개 중 1개 선택";
                AddLabel(copy, "character-kit").text =
                    $"체력 {candidate.Health}    운명 {candidate.Fate}%    {candidate.IronCoin.Name}    유물  {relicName}";
                options.Add(button);
            }
            options.Q<Button>().Focus();
        }

        private void ChooseCharacter(RunCharacter selected)
        {
            if (phase != Phase.SelectingCharacter || map != null) return;
            if (selected == RunCharacter.Traveler) ShowStarterRelics();
            else StartRun(selected, selected.StarterRelic);
        }

        private void ShowStarterRelics()
        {
            phase = Phase.SelectingStarter;
            mapView.Hide();
            battleView.style.display = DisplayStyle.None;
            popup.SetToolsVisible(false);
            root.Q("character-screen").style.display = DisplayStyle.None;
            choices.Title = "여행자의 시작 유물";
            choices.Instruction = "여정에 가져갈 유물을 하나 고르면 지도가 열립니다.";
            choices.Clear();
            // Going back to the character list keeps the same three choices.
            starterOffers ??= run.DrawRelics(3);
            foreach (var relic in starterOffers)
            {
                choices.AddRelicButton(relic, () =>
                {
                    if (phase == Phase.SelectingStarter) StartRun(RunCharacter.Traveler, relic);
                });
            }
            choices.AddButton("캐릭터 다시 고르기", ShowCharacterSelection, "cancel");
            choices.Show();
        }

        private void StartRun(RunCharacter selected, Relic starter)
        {
            if (map != null || starter == null) return;
            run.Start(selected, starter, useFixedMapSeed ? mapSeed : System.Guid.NewGuid().GetHashCode());
            choices.Hide();
            root.Q("character-screen").style.display = DisplayStyle.None;
            popup.SetToolsVisible(true);
            DrawCharacter();
            ShowMap();
        }

        private void DrawCharacter()
        {
            root.Q<Label>("player-name").text = character.Name;
            root.Q("player-emblem").AddToClassList(character.Icon);
            RefreshInventory();
        }

        private void ToggleAbility()
        {
            if (phase != Phase.Choosing || !selection.CanActivateAbility) return;
            selection.ToggleAbility();
            ClearNotice();
            UpdateSelection();
        }

        private void PeekCoin(int slot)
        {
            int before = battle.Fate;
            if (!selection.TryPeek(slot)) return;
            string face = FaceText(battle.Hand[slot], battle.PeekHeads);
            LogBattleEvent($"밑장 빼기 · {face} 확정 · 운명 {before}% → {battle.Fate}%");
            ShowNotice($"{face} 확정 · 이번 턴에 반드시 굴립니다.");
            UpdateSelection();
        }

        private void DrawAbility()
        {
            bool debtor = character == RunCharacter.Debtor;
            bool hideAbility = character == RunCharacter.Traveler || (debtor && selection.FixedCount != 1);
            ability.style.display = hideAbility ? DisplayStyle.None : DisplayStyle.Flex;
            ability.EnableInClassList("armed", selection.Betting || selection.PickingPeek);
            ability.SetEnabled(phase == Phase.Choosing && selection.CanActivateAbility);
            ability.text = debtor ? "추가 지정" : selection.Betting ? "베팅 취소" : selection.PickingPeek ? "미리 보기 취소"
                : battle.PeekSlot >= 0 ? "확인 완료"
                : character == RunCharacter.Trickster ? $"밑장 빼기 · {CoinBattle.PeekCost}%" : character.Ability;

            selectionCount.text = $"선택 {selection.Count}/{CoinBattle.Picks}";
        }
    }
}
