using System.Linq;
using UnityEngine.UIElements;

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
            rewardOptions.Clear();
            rewardHeading.text = $"{CurrentRoom.Floor}층 신전";
            switch (page)
            {
                case ShrinePage.Overview:
                    rewardInstruction.text = "유물 재련과 동전 강화 중 하나를 무료로 받을 수 있습니다.";
                    var reforge = AddRewardButton("유물 재련 · 발동 조건의 앞면과 뒷면 전환",
                        () => ShowShrine(ShrinePage.Relics));
                    reforge.SetEnabled(ownedRelics.Exists(relic => relic.Reforged != null));
                    var upgrade = AddRewardButton("동전 강화 · 동전 하나의 등급을 한 단계 올리기",
                        () => ShowShrine(ShrinePage.Coins));
                    upgrade.SetEnabled(wallet.Exists(coin => coin.CanUpgrade));
                    AddRewardButton("신전 나가기", AdvanceMap, "cancel");
                    break;
                case ShrinePage.Relics:
                    rewardInstruction.text = "현재 효과와 재련 후 효과를 비교하고 유물을 고르세요.";
                    foreach (Relic relic in ownedRelics.Where(item => item.Reforged != null))
                    {
                        var button = AddRewardButton("", () => ConfirmReforge(relic));
                        AddRelicIcon(button, relic);
                        var copy = new VisualElement { pickingMode = PickingMode.Ignore };
                        copy.AddToClassList("reward-copy");
                        button.Add(copy);
                        AddLabel(copy, "relic-title").text = relic.Name;
                        AddReforgeEffects(copy, relic);
                    }
                    AddRewardButton("다시 선택", () => ShowShrine(), "cancel");
                    break;
                case ShrinePage.Coins:
                    rewardInstruction.text = "지갑에서 동전 하나를 고르면 표시된 수치로 강화하고 신전을 떠납니다. 동전마다 한 번만 강화할 수 있습니다.";
                    for (int i = 0; i < wallet.Count; i++)
                    {
                        int slot = i;
                        BattleCoin coin = wallet[slot];
                        string preview = !coin.CanUpgrade ? $"{CoinFaces(coin)} · 강화 완료" :
                            $"{CoinFaces(coin)} → {CoinFaces(coin.Upgrade())}";
                        var button = AddCoinButton(coin, $"지갑 {slot + 1}번 · {preview}", () => UpgradeCoin(slot));
                        button.SetEnabled(coin.CanUpgrade);
                    }
                    AddRewardButton("다시 선택", () => ShowShrine(), "cancel");
                    break;
            }
            rewardScreen.style.display = DisplayStyle.Flex;
            rewardOptions.Children().OfType<Button>().First(button => button.enabledInHierarchy).Focus();
        }

        private static void AddReforgeEffects(VisualElement parent, Relic relic)
        {
            AddLabel(parent, "relic-description").text = $"현재 효과 · {relic.Description}";
            AddLabel(parent, "relic-description").text = $"재련 후 · {relic.Reforged.Description}";
        }

        private void ConfirmReforge(Relic relic)
        {
            if (!InShrine || relic.Reforged == null) return;
            rewardOptions.Clear();
            rewardHeading.text = $"{relic.Name}의 효과를 정말 바꿀까요?";
            rewardInstruction.text = "재련하면 이번 신전 방문이 끝납니다.";
            AddReforgeEffects(rewardOptions, relic);
            var cancel = AddRewardButton("취소", () => ShowShrine(ShrinePage.Relics), "cancel");
            AddRewardButton("재련 확정", () => ReforgeRelic(relic));
            cancel.Focus();
        }

        private void ReforgeRelic(Relic relic)
        {
            if (!InShrine || relic.Reforged == null) return;
            int index = ownedRelics.IndexOf(relic);
            if (index < 0) return;
            ownedRelics[index] = relic.Reforged;
            DrawInventory();
            ShowMap($"{relic.Name} 재련 완료 · {relic.Reforged.Description}");
        }

        private void UpgradeCoin(int slot)
        {
            if (!InShrine || slot < 0 || slot >= wallet.Count || !wallet[slot].CanUpgrade) return;
            BattleCoin upgraded = wallet[slot].Upgrade();
            wallet[slot] = upgraded;
            ShowMap($"동전 강화 완료 · {CoinFaces(upgraded)}");
        }
    }
}
