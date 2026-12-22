using System;
using BeforeTheTide.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeforeTheTide.UI
{
    public class DebugPanelController : MonoBehaviour
    {
        private GameManager _gm;
        private TMP_FontAsset _font;
        private Action _onToolUnlockChanged;
        private Action _onRefreshAll;

        private GameObject _panel;
        private TextMeshProUGUI _speedText;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font, Action onToolUnlockChanged, Action onRefreshAll)
        {
            _gm = gm;
            _font = font;
            _onToolUnlockChanged = onToolUnlockChanged;
            _onRefreshAll = onRefreshAll;

            _panel = UiBuilderHelper.CreatePanel("DebugPanel", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-272, -310), new Vector2(-10, -58), new Color(0.14f, 0.19f, 0.26f, 0.94f), false).gameObject;
            var dp = _panel.transform;

            _speedText = UiBuilderHelper.CreateText("DbgTitle", dp, "개발 패널 (F1) | x1", _font, 15f, UiBuilderHelper.ShovelYellow);
            UiBuilderHelper.SetRect(_speedText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -16), new Vector2(0, 26));

            AddBtn(dp, "x1", 8, -36, 56, () => { _gm.SetTimeSpeed(1f); _speedText.text = "개발 패널 (F1) | x1"; });
            AddBtn(dp, "x3", 68, -36, 56, () => { _gm.SetTimeSpeed(3f); _speedText.text = "개발 패널 (F1) | x3"; });
            AddBtn(dp, "x10", 128, -36, 60, () => { _gm.SetTimeSpeed(10f); _speedText.text = "개발 패널 (F1) | x10"; });
            AddBtn(dp, "닫기", 192, -36, 60, () => _panel.SetActive(false));

            AddBtn(dp, "+모래 1000", 8, -72, 120, () => { _gm.Wallet.AddSand(1000, true); _gm.Run.MoundRevealedThisRun = true; _onToolUnlockChanged?.Invoke(); });
            AddBtn(dp, "+물 500", 134, -72, 118, () => _gm.Wallet.AddWater(500, true));

            AddBtn(dp, "+조개 500", 8, -108, 120, () => _gm.Wallet.AddShells(500, true));
            AddBtn(dp, "+유리 200", 134, -108, 118, () => { _gm.State.SeaGlass += 200; _gm.State.HasCompletedFirstRun = true; _gm.State.NotifyChanged(); });

            AddBtn(dp, "스킬 쿨 초기화", 8, -144, 120, () => _gm.ActiveSkills?.ResetCooldowns());
            AddBtn(dp, "즉시 만조", 134, -144, 118, () => _gm.TideClock.TriggerHighTideNow());

            AddBtn(dp, "전체 해금", 8, -180, 120, () => { _gm.DebugUnlockAllForTest(); _onRefreshAll?.Invoke(); });
            AddBtn(dp, "스킬 트리", 134, -180, 118, () => _gm.OpenSkillTree());

            AddBtn(dp, "스테이지 +1", 8, -216, 120, () => { int maxS = _gm.Database.MaxStage; int ns = Mathf.Min(maxS, _gm.State.CurrentStage + 1); _gm.State.HighestUnlockedStage = Mathf.Max(_gm.State.HighestUnlockedStage, ns); _gm.SelectStageAndStart(ns); });
            AddBtn(dp, "스테이지 +3", 134, -216, 118, () => { int maxS = _gm.Database.MaxStage; int ns = Mathf.Min(maxS, _gm.State.CurrentStage + 3); _gm.State.HighestUnlockedStage = Mathf.Max(_gm.State.HighestUnlockedStage, ns); _gm.SelectStageAndStart(ns); });

            _panel.SetActive(false);
        }

        public void Toggle()
        {
            if (_panel != null) _panel.SetActive(!_panel.activeSelf);
        }

        public void CheckToggleHotkey()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                Toggle();
        }

        private void AddBtn(Transform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton("Dbg_" + label, parent, label, _font, 13f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, onClick);
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, 30);
        }
    }
}
