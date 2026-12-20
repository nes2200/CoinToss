using UnityEngine;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private VisualElement coinTip;
        private int inspectedCoin = -1;

        private void BuildCoinHand()
        {
            HideCoinTip();
            hand.Clear();
            cards.Clear();
            foreach (var view in tableCoins) view.gameObject.SetActive(false);
            // Deal the pose once. Resizing and hovering must not reroll gameplay or placement.
            int room = CurrentRoom.Floor * ExpeditionMap.Columns + CurrentRoom.Column;
            var poses = new System.Random(unchecked((map.Seed * 397 ^ room) * 397 ^ battle.Turn));
            int high = poses.Next(battle.Hand.Count);
            int low = (high + 1 + poses.Next(battle.Hand.Count - 1)) % battle.Hand.Count;
            for (int i = 0; i < battle.Hand.Count; i++)
            {
                int slot = i;
                var button = new Button(() => Toggle(slot));
                button.AddToClassList("coin-card");
                float yaw = (float)poses.NextDouble() * 16f - 8f;
                int dy = slot == high ? -poses.Next(4, 8) : slot == low ? poses.Next(4, 8) : poses.Next(-2, 3);
                var offset = new Vector2(poses.Next(-4, 5), dy);
                var model = DealCoin(slot, battle.Hand[slot], yaw);
                CoinDisc disc = null;
                if (model) button.AddToClassList("table-slot");
                else
                {
                    disc = new CoinDisc(battle.Hand[slot]);
                    button.Add(disc);
                }
                var badge = AddLabel(button, "order-badge");
                cards.Add(new CoinCard
                {
                    Button = button, Disc = disc, Order = badge, Model = model,
                    Offset = offset, Yaw = yaw
                });
                button.RegisterCallback<PointerEnterEvent>(_ => ShowCoinTip(slot));
                button.RegisterCallback<PointerLeaveEvent>(_ => DismissCoinTip(slot));
                button.RegisterCallback<FocusInEvent>(_ => ShowCoinTip(slot));
                button.RegisterCallback<FocusOutEvent>(_ => DismissCoinTip(slot));
                hand.Add(button);
            }
            LayoutCoinHand(hand.contentRect.width);
        }

        private void OnHandGeometryChanged(GeometryChangedEvent evt)
        {
            if (!Mathf.Approximately(evt.newRect.width, evt.oldRect.width))
                LayoutCoinHand(hand.contentRect.width);
        }

        private void LayoutCoinHand(float width)
        {
            if (!(width > 0f) || cards.Count == 0) return;
            // Six points around the projected metal are reserved for the selection outline.
            const float minDiameter = 78f, minStep = 78f, maxGap = 22f;
            float maxDiameter = Mathf.Clamp(width * .102f + 6f, minDiameter, 96f);
            int capacity = 1 + Mathf.FloorToInt(Mathf.Max(0f, width - minDiameter) / minStep);
            int rows = Mathf.CeilToInt((float)cards.Count / capacity);
            int columns = Mathf.CeilToInt((float)cards.Count / rows);
            float diameter = Mathf.Clamp(width / columns, minDiameter, maxDiameter);
            const float rowGap = 30f, topInset = 4f;
            hand.style.height = topInset + rows * diameter + (rows - 1) * rowGap;
            for (int start = 0; start < cards.Count; start += columns)
            {
                int count = Mathf.Min(columns, cards.Count - start);
                float step = count == 1 ? 0f : Mathf.Min(diameter + maxGap, (width - diameter) / (count - 1));
                float left = (width - diameter - (count - 1) * step) * .5f;
                float roomForOffset = Mathf.Max(0f, (step - diameter) * .5f);
                for (int i = 0; i < count; i++)
                {
                    var card = cards[start + i];
                    var button = card.Button;
                    button.style.left = left + i * step + Mathf.Clamp(card.Offset.x, -roomForOffset, roomForOffset);
                    button.style.top = topInset + (start / columns) * (diameter + rowGap) + card.Offset.y;
                    button.style.width = diameter;
                    button.style.height = diameter;
                }
            }
        }

        private void ShowCoinTip(int slot)
        {
            if (phase != Phase.Choosing || !battleView.enabledInHierarchy || slot >= cards.Count) return;
            if (inspectedCoin >= 0) cards[inspectedCoin].Button.RemoveFromClassList("inspected");
            inspectedCoin = slot;
            var card = cards[slot];
            var coin = battle.Hand[slot];
            card.Button.AddToClassList("inspected");
            coinTip.Clear();
            var preview = new CoinDisc(coin);
            preview.SetFate(card.FixedFace);
            preview.AddToClassList("preview-disc");
            coinTip.Add(preview);
            var details = new VisualElement { pickingMode = PickingMode.Ignore };
            details.AddToClassList("coin-details");
            coinTip.Add(details);
            AddLabel(details, "coin-tip-title").text = $"{coin.GradeName} 동전" + (coin.IsUpgraded ? " · 강화됨" : "");
            AddLabel(details, "coin-tip-face").text = DescribeFace(coin, true, card.FixedFace);
            AddLabel(details, "coin-tip-face").text = DescribeFace(coin, false, card.FixedFace);

            float panelWidth = Mathf.Min(390f, battleView.contentRect.width - 12f);
            Vector2 anchor = battleView.WorldToLocal(new Vector2(card.Button.worldBound.center.x, card.Button.worldBound.yMin));
            coinTip.style.width = panelWidth;
            coinTip.style.left = Mathf.Clamp(anchor.x - panelWidth * .5f, 6f, battleView.contentRect.width - panelWidth - 6f);
            coinTip.style.bottom = battleView.contentRect.height - anchor.y + 8f;
            coinTip.style.display = DisplayStyle.Flex;
        }

        private static string DescribeFace(BattleCoin coin, bool heads, bool? fixedFace)
        {
            CoinEffect effect = heads ? coin.Heads : coin.Tails;
            int power = coin.PowerFor(effect);
            string description = effect switch
            {
                CoinEffect.Attack => $"공격 · 적에게 피해 {power}",
                CoinEffect.Guard => $"방어 · 방어도 {power} 획득",
                CoinEffect.Heal => $"회복 · 내 체력 {power} 회복",
                CoinEffect.Drain => $"흡혈 · 피해 {power}, 준 피해만큼 회복",
                _ => throw new System.ArgumentOutOfRangeException(nameof(effect))
            };
            return $"{(heads ? "앞면" : "뒷면")}  {description}" + (fixedFace == heads ? " · 확정" : "");
        }

        private void DismissCoinTip(int slot)
        {
            if (inspectedCoin == slot) HideCoinTip();
        }

        private void HideCoinTip()
        {
            if (inspectedCoin < 0) return;
            cards[inspectedCoin].Button.RemoveFromClassList("inspected");
            inspectedCoin = -1;
            coinTip.style.display = DisplayStyle.None;
        }
    }
}
