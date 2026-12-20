using System;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    internal enum RewardPage { Overview, Relics, Coins }

    internal sealed class VictoryRewardView
    {
        private readonly RunState run;
        private readonly ChoicePanelView choices;
        private readonly Action onClaim, completeVictory;
        private VictoryRewards rewards => run.Rewards;
        public RewardPage Page { get; private set; }

        public VictoryRewardView(RunState run, ChoicePanelView choices, Action onClaim, Action completeVictory)
        {
            this.run = run;
            this.choices = choices;
            this.onClaim = onClaim;
            this.completeVictory = completeVictory;
        }

        public void Show(RewardPage page)
        {
            if (rewards == null) return;
            Page = page;
            choices.Clear();
            switch (page)
            {
                case RewardPage.Overview:
                    choices.Title = $"{run.CurrentRoom.Title} 승리 보상";
                    choices.Instruction = $"판돈 +{rewards.Stakes} 지급 완료 · 보유 판돈 {run.Stakes}";
                    if (rewards.Kind == RoomKind.Elite)
                    {
                        DrawEliteChoices();
                        choices.AddButton("지도로 돌아가기", completeVictory, "cancel");
                        break;
                    }
                    if (rewards.Kind == RoomKind.Boss)
                        choices.Instruction += $"\n{run.Character.BossLine}\n유물과 동전을 각각 하나씩 고를 수 있습니다. 원하는 보상만 받고 떠나세요.";
                    if (rewards.Relics.Count == 1 && rewards.TakenRelic == null)
                        AddRelicChoice(rewards.Relics[0]);
                    else if (rewards.Relics.Count > 0)
                    {
                        var relic = rewards.TakenRelic;
                        var button = choices.AddButton(relic == null ? "유물 고르기" : $"획득한 유물 · {relic.Name}",
                            () => Show(RewardPage.Relics));
                        button.SetEnabled(relic == null);
                    }
                    if (rewards.Coins.Count == 1 && !rewards.TakenCoin.HasValue)
                    {
                        BattleCoin offer = rewards.Coins[0];
                        choices.AddCoinButton(offer, $"동전 받기 · {CoinFaces(offer)}", () => ClaimCoin(offer));
                    }
                    else if (rewards.Coins.Count > 0)
                    {
                        var coin = rewards.TakenCoin;
                        var button = choices.AddButton(coin.HasValue ? $"획득한 동전 · {coin.Value.Name}" : "동전 고르기",
                            () => Show(RewardPage.Coins));
                        button.SetEnabled(!coin.HasValue);
                    }
                    choices.AddButton("지도로 돌아가기", completeVictory, "cancel");
                    break;
                case RewardPage.Relics:
                    choices.Title = "유물 고르기";
                    choices.Instruction = "유물 하나를 고르거나 보상 목록으로 돌아가세요.";
                    foreach (Relic relic in rewards.Relics)
                    {
                        AddRelicChoice(relic);
                    }
                    choices.AddButton("선택하지 않음", BackToRewards, "cancel");
                    break;
                case RewardPage.Coins:
                    choices.Title = "동전 고르기";
                    choices.Instruction = $"현재 지갑 {run.Wallet.Count}개 · 받을 동전 하나를 고르세요.";
                    foreach (BattleCoin coin in rewards.Coins)
                    {
                        choices.AddCoinButton(coin, CoinFaces(coin), () => ClaimCoin(coin));
                    }
                    choices.AddButton("선택하지 않음", BackToRewards, "cancel");
                    break;
            }
            choices.Show();
        }

        private Button AddRelicChoice(Relic relic)
        {
            var button = choices.AddRelicButton(relic, () => ClaimReward(relic));
            if (run.Owns(relic) || (relic.Reforged != null && run.Owns(relic.Reforged)))
                AddLabel(button, "relic-description").text = "추가 보유 · 개별 발동";
            return button;
        }

        private void DrawEliteChoices()
        {
            if (rewards.TakenRelic != null)
                choices.Instruction += $"\n획득한 유물 · {rewards.TakenRelic.DisplayName}";
            else if (rewards.TakenCoin.HasValue)
                choices.Instruction += $"\n획득한 동전 · {rewards.TakenCoin.Value.Name}";
            else
            {
                choices.Instruction += "\n희귀 유물과 은 동전 중 하나를 고르세요.";
                AddRelicChoice(rewards.Relics[0]);
                BattleCoin coin = rewards.Coins[0];
                choices.AddCoinButton(coin, CoinFaces(coin), () => ClaimCoin(coin));
            }
        }

        private void BackToRewards() => Show(RewardPage.Overview);

        private void ClaimReward(Relic relic)
        {
            if (!run.TryClaim(relic)) return;
            onClaim();
            BackToRewards();
        }

        private void ClaimCoin(BattleCoin coin)
        {
            if (!run.TryClaim(coin)) return;
            onClaim();
            BackToRewards();
        }
    }
}
