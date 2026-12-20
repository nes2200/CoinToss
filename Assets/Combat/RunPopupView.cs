using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    internal sealed class RunPopupView
    {
        private VisualElement gameSurface, runTools, runPopup, menuOptions;
        private Button openMenu, openLog, closePopup, abandon, popupOpener;
        private Label popupTitle, logEntries;
        private ScrollView logScroll;
        private readonly IReadOnlyList<string> runLog;
        private readonly Action<bool> onPause;
        private readonly Action onAbandon;
        public bool IsOpen { get; private set; }

        public RunPopupView(VisualElement root, IReadOnlyList<string> log, Action<bool> pause, Action abandonRun)
        {
            runLog = log;
            onPause = pause;
            onAbandon = abandonRun;
            gameSurface = root.Q("game-surface");
            runTools = root.Q("run-tools");
            runPopup = root.Q("run-popup");
            menuOptions = root.Q("menu-options");
            popupTitle = root.Q<Label>("popup-title");
            logScroll = root.Q<ScrollView>("log-scroll");
            logEntries = root.Q<Label>("log-entries");
            openMenu = root.Q<Button>("open-menu");
            openLog = root.Q<Button>("open-log");
            closePopup = root.Q<Button>("close-popup");
            abandon = root.Q<Button>("abandon");
            root.Q<Button>("settings").SetEnabled(false);
            openMenu.clicked += OpenMenu;
            openLog.clicked += OpenLog;
            closePopup.clicked += CloseRunPopup;
            abandon.clicked += AbandonRun;
            runPopup.RegisterCallback<KeyDownEvent>(OnPopupKeyDown);
            runPopup.style.display = DisplayStyle.None;
            gameSurface.SetEnabled(true);
            runTools.SetEnabled(true);
            abandon.SetEnabled(true);
        }

        public void SetToolsVisible(bool visible) =>
            runTools.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private void AbandonRun()
        {
            abandon.SetEnabled(false);
            onAbandon();
        }

        public void Detach()
        {
            openMenu.clicked -= OpenMenu;
            openLog.clicked -= OpenLog;
            closePopup.clicked -= CloseRunPopup;
            abandon.clicked -= AbandonRun;
            runPopup.UnregisterCallback<KeyDownEvent>(OnPopupKeyDown);
            if (IsOpen) CloseRunPopup();
        }

        private void OpenMenu() => OpenRunPopup(false);
        private void OpenLog() => OpenRunPopup(true);

        private void OpenRunPopup(bool showLog)
        {
            if (IsOpen) return;
            IsOpen = true;
            onPause(true);
            popupOpener = showLog ? openLog : openMenu;
            gameSurface.SetEnabled(false);
            runTools.SetEnabled(false);
            popupTitle.text = showLog ? "전투 로그" : "메뉴";
            menuOptions.style.display = showLog ? DisplayStyle.None : DisplayStyle.Flex;
            logScroll.style.display = showLog ? DisplayStyle.Flex : DisplayStyle.None;
            if (showLog)
            {
                var newestFirst = new List<string>(runLog);
                newestFirst.Reverse();
                logEntries.text = newestFirst.Count == 0 ? "아직 전투 기록이 없습니다." : string.Join("\n", newestFirst);
                logScroll.scrollOffset = Vector2.zero;
            }
            runPopup.style.display = DisplayStyle.Flex;
            closePopup.Focus();
        }

        private void OnPopupKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape) return;
            evt.StopPropagation();
            CloseRunPopup();
        }

        private void CloseRunPopup()
        {
            if (!IsOpen) return;
            runPopup.style.display = DisplayStyle.None;
            gameSurface.SetEnabled(true);
            runTools.SetEnabled(true);
            IsOpen = false;
            onPause(false);
            popupOpener.Focus();
        }
    }
}
