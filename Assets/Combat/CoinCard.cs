using UnityEngine;
using UnityEngine.UIElements;
using static CoinToss.ChoicePanelView;

namespace CoinToss
{
    internal sealed class CoinCard
    {
        public Button Button;
        public CoinDisc Disc;
        public Label Order;
        public CopperCoinView Model;
        public bool? FixedFace;
        public float Lift;
        public Vector2 Offset;
        public float Yaw;
    }

    // Used in the inspection panel and as a fallback when no 3D model is available.
    internal sealed class CoinDisc : VisualElement
    {
        private readonly VisualElement heads;
        private readonly VisualElement tails;
        public CoinDisc(BattleCoin coin)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("coin-disc");
            AddToClassList(GradeClass(coin));
            heads = AddFace(coin, coin.Heads);
            heads.AddToClassList("upper-face");
            tails = AddFace(coin, coin.Tails);
            if (coin.IsUpgraded) AddLabel(this, "upgrade-mark").text = "✦";
        }

        private VisualElement AddFace(BattleCoin coin, CoinEffect effect)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("engraving");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("effect-icon");
            icon.AddToClassList("effect-" + effect.ToString().ToLowerInvariant());
            row.Add(icon);
            AddLabel(row, "effect-power").text = coin.PowerFor(effect).ToString();
            var fateMark = new VisualElement { pickingMode = PickingMode.Ignore };
            fateMark.AddToClassList("fate-lock");
            row.Add(fateMark);
            Add(row);
            return row;
        }

        public void SetFate(bool? face)
        {
            heads.EnableInClassList("fixed-face", face == true);
            tails.EnableInClassList("fixed-face", face == false);
            heads.EnableInClassList("muted-face", face == false);
            tails.EnableInClassList("muted-face", face == true);
        }

        public void Reveal(bool isHeads)
        {
            SetFate(null);
            (isHeads ? tails : heads).style.display = DisplayStyle.None;
            AddToClassList("landed");
        }
    }
}
