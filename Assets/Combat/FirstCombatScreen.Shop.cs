using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private const int RelicPrice = 18;
        private const int CoinPrice = 8;
        private const int CoinSaleValue = 3;

        private List<Relic> shopRelics;
        private List<BattleCoin> shopCoins;
        private readonly HashSet<BattleCoin> purchasedShopCoins = new HashSet<BattleCoin>();
        private bool InShop => phase == Phase.Visiting && CurrentRoom?.Kind == RoomKind.Shop;

        private void StockShop()
        {
            shopRelics = run.DrawRelics(3);
            shopCoins = VictoryRewards.DrawCoinOffers(count: 3);
            purchasedShopCoins.Clear();
        }

        private void ShowShop(bool selling = false, string receipt = "")
        {
            if (!InShop) return;
            mapView.Hide();
            choices.Clear();
            choices.Title = selling ? "보유 동전 팔기" : $"{CurrentRoom.Floor}층 상점";
            choices.Instruction = $"보유 판돈 {run.Stakes} · 지갑 {run.Wallet.Count}개";
            if (receipt.Length > 0) choices.Instruction += $"\n{receipt}";

            if (selling)
            {
                AddLabel(choices.Options, "reward-instruction").text =
                    $"동전 하나를 팔면 판돈 {CoinSaleValue}을 받습니다. 지갑에는 최소 {CoinBattle.HandSize}개가 필요합니다.";
                foreach (var group in run.Wallet.GroupBy(coin => coin))
                {
                    BattleCoin coin = group.Key;
                    var button = choices.AddCoinButton(coin, $"{CoinFaces(coin)} · 보유 {group.Count()}개 · 1개 팔기",
                        () => SellCoin(coin));
                    button.SetEnabled(run.Wallet.Count > CoinBattle.HandSize);
                }
                choices.AddButton("상품 보기", () => ShowShop(), "cancel");
            }
            else
            {
                AddLabel(choices.Options, "reward-instruction").text = shopRelics.Count == 0
                    ? "판매할 유물을 모두 보유하고 있습니다." : $"유물 구매 · 개당 판돈 {RelicPrice}";
                foreach (Relic relic in shopRelics)
                {
                    bool sold = run.Owns(relic);
                    var button = choices.AddRelicButton(relic, () => BuyRelic(relic));
                    if (sold) AddLabel(button, "relic-description").text = "품절";
                    button.SetEnabled(!sold && run.Stakes >= RelicPrice);
                }
                AddLabel(choices.Options, "reward-instruction").text = $"동전 구매 · 개당 판돈 {CoinPrice}";
                foreach (BattleCoin coin in shopCoins)
                {
                    bool sold = purchasedShopCoins.Contains(coin);
                    var button = choices.AddCoinButton(coin, CoinFaces(coin) + (sold ? " · 품절" : ""), () => BuyCoin(coin));
                    button.SetEnabled(!sold && run.Stakes >= CoinPrice);
                }
                choices.AddButton($"보유 동전 팔기 · 개당 판돈 +{CoinSaleValue}", () => ShowShop(true));
                choices.AddButton("상점 나가기", AdvanceMap, "cancel");
            }

            choices.Show();
        }

        private void BuyRelic(Relic relic)
        {
            if (!InShop || !shopRelics.Contains(relic) || !run.TryBuyRelic(relic, RelicPrice)) return;
            DrawInventory();
            DrawRunTotals();
            ShowShop(receipt: $"{relic.Name} 구매 · 판돈 −{RelicPrice}");
        }

        private void BuyCoin(BattleCoin coin)
        {
            if (!InShop || !shopCoins.Contains(coin) || purchasedShopCoins.Contains(coin)) return;
            if (!run.TryBuyCoin(coin, CoinPrice)) return;
            purchasedShopCoins.Add(coin);
            DrawRunTotals();
            ShowShop(receipt: $"{coin.Name} 구매 · 판돈 −{CoinPrice}");
        }

        private void SellCoin(BattleCoin coin)
        {
            if (!InShop || !run.TrySellCoin(coin, CoinSaleValue)) return;
            DrawRunTotals();
            ShowShop(receipt: $"{coin.Name} 1개 판매 · 판돈 +{CoinSaleValue}");
        }
    }
}
