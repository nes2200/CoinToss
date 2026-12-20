using System.Linq;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private enum ShrinePage { Overview, Relics, Coins }
        private bool InShrine => phase == Phase.Visiting && CurrentRoom?.Kind == RoomKind.Shrine;

        private void ShowShrine(ShrinePage page = ShrinePage.Overview)
        {
            if (!InShrine) return;
            mapView.Hide();
            choices.Clear();
            choices.Title = $"{CurrentRoom.Floor}층 신전";
            switch (page)
            {
                case ShrinePage.Overview:
                    choices.Instruction = "유물 재련과 동전 강화 중 하나를 무료로 받을 수 있습니다.";
                    var reforge = choices.AddButton("유물 재련 · 발동 조건의 앞면과 뒷면 전환",
                        () => ShowShrine(ShrinePage.Relics));
                    reforge.SetEnabled(run.OwnedRelics.Any(relic => relic.Reforged != null));
                    var upgrade = choices.AddButton("동전 강화 · 동전 하나의 등급을 한 단계 올리기",
                        () => ShowShrine(ShrinePage.Coins));
                    upgrade.SetEnabled(run.Wallet.Any(coin => coin.CanUpgrade));
                    choices.AddButton("신전 나가기", AdvanceMap, "cancel");
                    break;
                case ShrinePage.Relics:
                    choices.Instruction = "현재 효과와 재련 후 효과를 비교하고 유물을 고르세요.";
                    foreach (Relic relic in run.OwnedRelics.Where(item => item.Reforged != null))
                    {
                        var button = choices.AddButton("", () => ConfirmReforge(relic));
                        AddRelicIcon(button, relic);
                        var copy = new VisualElement { pickingMode = PickingMode.Ignore };
                        copy.AddToClassList("reward-copy");
                        button.Add(copy);
                        AddLabel(copy, "relic-title").text = relic.Name;
                        AddReforgeEffects(copy, relic);
                    }
                    choices.AddButton("다시 선택", () => ShowShrine(), "cancel");
                    break;
                case ShrinePage.Coins:
                    choices.Instruction = "지갑에서 동전 하나를 고르면 표시된 수치로 강화하고 신전을 떠납니다. 동전마다 한 번만 강화할 수 있습니다.";
                    for (int i = 0; i < run.Wallet.Count; i++)
                    {
                        int slot = i;
                        BattleCoin coin = run.Wallet[slot];
                        string preview = !coin.CanUpgrade ? $"{CoinFaces(coin)} · 강화 완료" :
                            $"{CoinFaces(coin)} → {CoinFaces(coin.Upgrade())}";
                        var button = choices.AddCoinButton(coin, $"지갑 {slot + 1}번 · {preview}", () => UpgradeCoin(slot));
                        button.SetEnabled(coin.CanUpgrade);
                    }
                    choices.AddButton("다시 선택", () => ShowShrine(), "cancel");
                    break;
            }
            choices.Show();
        }

        private static void AddReforgeEffects(VisualElement parent, Relic relic)
        {
            AddLabel(parent, "relic-description").text = $"현재 효과 · {relic.Description}";
            AddLabel(parent, "relic-description").text = $"재련 후 · {relic.Reforged.Description}";
        }

        private void ConfirmReforge(Relic relic)
        {
            if (!InShrine || relic.Reforged == null) return;
            choices.Clear();
            choices.Title = $"{relic.Name}의 효과를 정말 바꿀까요?";
            choices.Instruction = "재련하면 이번 신전 방문이 끝납니다.";
            AddReforgeEffects(choices.Options, relic);
            var cancel = choices.AddButton("취소", () => ShowShrine(ShrinePage.Relics), "cancel");
            choices.AddButton("재련 확정", () => ReforgeRelic(relic));
            cancel.Focus();
        }

        private void ReforgeRelic(Relic relic)
        {
            if (!InShrine || !run.TryReforge(relic)) return;
            DrawInventory();
            ShowMap($"{relic.Name} 재련 완료 · {relic.Reforged.Description}");
        }

        private void UpgradeCoin(int slot)
        {
            if (!InShrine || !run.TryUpgrade(slot)) return;
            ShowMap($"동전 강화 완료 · {CoinFaces(run.Wallet[slot])}");
        }
    }
}
