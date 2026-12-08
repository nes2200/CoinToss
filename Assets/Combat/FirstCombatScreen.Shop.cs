using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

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
            shopRelics = Relic.DrawVictoryRewards(ownedRelics);
            shopCoins = VictoryRewards.DrawCoinOffers();
            purchasedShopCoins.Clear();
        }

        private void ShowShop(bool selling = false, string receipt = "")
        {
            if (!InShop) return;
            mapView.Hide();
            rewardOptions.Clear();
            rewardHeading.text = selling ? "보유 동전 팔기" : $"{CurrentRoom.Floor}층 상점";
            rewardInstruction.text = $"보유 판돈 {stakes} · 지갑 {wallet.Count}개";
            if (receipt.Length > 0) rewardInstruction.text += $"\n{receipt}";

            if (selling)
            {
                AddLabel(rewardOptions, "reward-instruction").text =
                    $"동전 하나를 팔면 판돈 {CoinSaleValue}을 받습니다. 지갑에는 최소 {CoinBattle.HandSize}개가 필요합니다.";
                foreach (var group in wallet.GroupBy(coin => coin))
                {
                    BattleCoin coin = group.Key;
                    var button = AddCoinButton(coin, $"{CoinFaces(coin)} · 보유 {group.Count()}개 · 1개 팔기",
                        () => SellCoin(coin));
                    button.SetEnabled(wallet.Count > CoinBattle.HandSize);
                }
                AddRewardButton("상품 보기", () => ShowShop(), "cancel");
            }
            else
            {
                AddLabel(rewardOptions, "reward-instruction").text = shopRelics.Count == 0
                    ? "판매할 유물을 모두 보유하고 있습니다." : $"유물 구매 · 개당 판돈 {RelicPrice}";
                foreach (Relic relic in shopRelics)
                {
                    bool sold = ownedRelics.Contains(relic);
                    var button = AddRewardButton("", () => BuyRelic(relic));
                    AddRelicIcon(button, relic);
                    AddRelicText(button, relic, "reward-copy");
                    if (sold) AddLabel(button, "relic-description").text = "품절";
                    button.SetEnabled(!sold && stakes >= RelicPrice);
                }
                AddLabel(rewardOptions, "reward-instruction").text = $"동전 구매 · 개당 판돈 {CoinPrice}";
                foreach (BattleCoin coin in shopCoins)
                {
                    bool sold = purchasedShopCoins.Contains(coin);
                    var button = AddCoinButton(coin, CoinFaces(coin) + (sold ? " · 품절" : ""), () => BuyCoin(coin));
                    button.SetEnabled(!sold && stakes >= CoinPrice);
                }
                AddRewardButton($"보유 동전 팔기 · 개당 판돈 +{CoinSaleValue}", () => ShowShop(true));
                AddRewardButton("상점 나가기", AdvanceMap, "cancel");
            }

            rewardScreen.style.display = DisplayStyle.Flex;
            rewardOptions.Children().OfType<Button>().First(button => button.enabledInHierarchy).Focus();
        }

        private void BuyRelic(Relic relic)
        {
            if (!InShop || stakes < RelicPrice || !shopRelics.Contains(relic) || ownedRelics.Contains(relic)) return;
            stakes -= RelicPrice;
            ownedRelics.Add(relic);
            DrawInventory();
            DrawRunTotals();
            ShowShop(receipt: $"{relic.Name} 구매 · 판돈 −{RelicPrice}");
        }

        private void BuyCoin(BattleCoin coin)
        {
            if (!InShop || stakes < CoinPrice || !shopCoins.Contains(coin) || !purchasedShopCoins.Add(coin)) return;
            stakes -= CoinPrice;
            wallet.Add(coin);
            DrawRunTotals();
            ShowShop(receipt: $"{coin.Name} 구매 · 판돈 −{CoinPrice}");
        }

        private void SellCoin(BattleCoin coin)
        {
            if (!InShop || wallet.Count <= CoinBattle.HandSize || !wallet.Remove(coin)) return;
            stakes += CoinSaleValue;
            DrawRunTotals();
            ShowShop(receipt: $"{coin.Name} 1개 판매 · 판돈 +{CoinSaleValue}");
        }
    }
}
