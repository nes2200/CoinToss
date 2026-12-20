using System;
using UnityEngine.UIElements;

namespace CoinToss
{
    internal sealed class ChoicePanelView
    {
        public static string FaceText(BattleCoin coin, bool heads)
        {
            CoinEffect effect = heads ? coin.Heads : coin.Tails;
            return $"{(heads ? "앞면" : "뒷면")}   {CoinBattle.NameOf(effect)}  {coin.PowerFor(effect)}";
        }

        public static string CoinFaces(BattleCoin coin) => $"[{coin.GradeName}] {FaceText(coin, true)} / {FaceText(coin, false)}";

        private readonly VisualElement screen;
        private readonly Label heading, instruction;
        public VisualElement Options { get; }
        public string Title { set => heading.text = value; }
        public string Instruction { get => instruction.text; set => instruction.text = value; }

        public ChoicePanelView(VisualElement root)
        {
            screen = root.Q("reward-screen");
            Options = screen.Q("reward-options");
            heading = screen.Q<Label>("reward-heading");
            instruction = screen.Q<Label>("reward-instruction");
        }

        public void Clear() => Options.Clear();

        public void Hide()
        {
            screen.style.display = DisplayStyle.None;
            Clear();
        }

        public void Show()
        {
            screen.style.display = DisplayStyle.Flex;
            foreach (var element in Options.Children())
            {
                if (!(element is Button) || !element.enabledInHierarchy) continue;
                element.Focus();
                break;
            }
        }

        public Button AddButton(string title, System.Action onClick, string styleClass = "reward-choice")
        {
            var button = new Button(onClick) { text = title };
            button.AddToClassList(styleClass);
            Options.Add(button);
            return button;
        }

        public Button AddCoinButton(BattleCoin coin, string title, System.Action onClick)
        {
            Button button = AddButton(title, onClick);
            button.AddToClassList("coin-choice");
            button.AddToClassList(GradeClass(coin));
            return button;
        }

        public Button AddRelicButton(Relic relic, Action onClick)
        {
            var button = AddButton("", onClick);
            AddRelicIcon(button, relic);
            AddRelicText(button, relic, "reward-copy");
            return button;
        }

        public static void AddRelicIcon(VisualElement parent, Relic relic)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("relic-icon");
            icon.AddToClassList(relic.IconClass);
            parent.Add(icon);
        }

        public static void AddRelicText(VisualElement parent, Relic relic, string layoutClass)
        {
            var copy = new VisualElement { pickingMode = PickingMode.Ignore };
            copy.AddToClassList(layoutClass);
            AddLabel(copy, "relic-title").text = relic.DisplayName;
            AddLabel(copy, "relic-description").text = relic.Description;
            parent.Add(copy);
        }

        public static Label AddLabel(VisualElement parent, string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        public static string GradeClass(BattleCoin coin) => "grade-" + coin.Grade.ToString().ToLowerInvariant();
    }
}
