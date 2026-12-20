using System;
using UnityEngine.UIElements;

namespace CoinToss
{
    internal sealed class CheatPanelView
    {
        private readonly VisualElement mapScreen, battleView, cheatPanel;
        private readonly Button mapCheats, battleCheats, closeCheats, clearStage, fillFate;
        private readonly Button mapHackOn, mapHackOff;
        private readonly Label cheatContext;
        private readonly Action onOpen, onClear, onFill;
        private readonly Action<bool> onReveal;
        private Button opener;
        public bool IsOpen => cheatPanel.style.display.value == DisplayStyle.Flex;

        public CheatPanelView(VisualElement root, Action open, Action clear, Action fill, Action<bool> reveal)
        {
            onOpen = open;
            onClear = clear;
            onFill = fill;
            onReveal = reveal;
            battleView = root.Q("battle-view");
            mapScreen = root.Q("map-screen");
            cheatPanel = root.Q("cheat-panel");
            cheatPanel.style.display = DisplayStyle.None;
            cheatContext = root.Q<Label>("cheat-context");
            mapCheats = root.Q<Button>("map-cheats");
            battleCheats = root.Q<Button>("battle-cheats");
            closeCheats = root.Q<Button>("close-cheats");
            clearStage = root.Q<Button>("clear-stage");
            fillFate = root.Q<Button>("fill-fate");
            mapHackOn = root.Q<Button>("map-hack-on");
            mapHackOff = root.Q<Button>("map-hack-off");
            mapHackOn.clicked += EnableMapHack;
            mapHackOff.clicked += DisableMapHack;
            mapCheats.clicked += OpenFromMap;
            battleCheats.clicked += OpenFromBattle;
            closeCheats.clicked += Close;
            clearStage.clicked += onClear;
            fillFate.clicked += onFill;
        }

        public void Detach()
        {
            Close();
            mapCheats.clicked -= OpenFromMap;
            battleCheats.clicked -= OpenFromBattle;
            closeCheats.clicked -= Close;
            clearStage.clicked -= onClear;
            fillFate.clicked -= onFill;
            mapHackOn.clicked -= EnableMapHack;
            mapHackOff.clicked -= DisableMapHack;
        }

        private void OpenFromMap() => OpenFrom(mapCheats);
        private void OpenFromBattle() => OpenFrom(battleCheats);

        private void OpenFrom(Button button)
        {
            opener = button;
            onOpen();
        }

        public void Show(MapRoom clearableRoom, bool mapHackEnabled)
        {
            cheatContext.text = clearableRoom != null
                ? $"클리어할 장소 · {clearableRoom.Floor}층 {clearableRoom.Title}"
                : "진행 중인 스테이지가 없습니다.";
            clearStage.SetEnabled(clearableRoom != null);
            mapHackOn.SetEnabled(!mapHackEnabled);
            mapHackOff.SetEnabled(mapHackEnabled);
            mapScreen.SetEnabled(false);
            battleView.SetEnabled(false);
            cheatPanel.style.display = DisplayStyle.Flex;
            closeCheats.Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            cheatPanel.style.display = DisplayStyle.None;
            mapScreen.SetEnabled(true);
            battleView.SetEnabled(true);
            opener?.Focus();
        }

        private void EnableMapHack() => onReveal(true);
        private void DisableMapHack() => onReveal(false);
    }
}
