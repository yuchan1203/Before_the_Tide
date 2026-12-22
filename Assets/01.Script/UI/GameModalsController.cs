using System;
using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Defense;
using BeforeTheTide.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class GameModalsController : MonoBehaviour
    {
        private const int MaxRows = 4;
        private const float RowStagger = 0.16f;
        private const float RewardCountSec = 0.7f;

        private GameManager _gm;
        private TMP_FontAsset _font;
        private Action _openTree;

        private GameObject _result;
        private UiMotion _resultCard;
        private TextMeshProUGUI _resultTitle;
        private readonly List<TextMeshProUGUI> _rows = new List<TextMeshProUGUI>(MaxRows);
        private GameObject _rewardRow;
        private TextMeshProUGUI _rewardText;
        private double _reward;
        private float _rewardT = 1f;
        private int _breaches;

        private GameObject _ending;
        private UiMotion _endingCard;

        private GameObject _settings;
        private UiMotion _settingsCard;
        private TextMeshProUGUI _settingsInfo;

        private GameObject _resetConfirm;
        private UiMotion _resetConfirmCard;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font, Action openTree)
        {
            _gm = gm;
            _font = font;
            _openTree = openTree;
            _gm.Defense.OnBreached += _ => _breaches++;
            BuildResult(root);
            BuildEnding(root);
            BuildSettings(root);
            BuildResetConfirm(root);
        }

        public void CloseResults()
        {
            _breaches = 0;
            _result.SetActive(false);
            _ending.SetActive(false);
        }

        public void OpenResult(WaveResult r)
        {
            if (r.Stage >= _gm.Database.MaxStage)
            {
                _ending.SetActive(true);
                _endingCard.Show();
                return;
            }

            _result.SetActive(true);
            _resultCard.Show();
            _resultTitle.text = $"스테이지 {r.Stage} 지켜 냈다!";
            int n = 0;
            SetRow(n++, $"내 벽 {NumberFormat.Format(r.WallPower)}   파도 {NumberFormat.Format(r.WavePower)}");
            SetRow(n++, _breaches == 0 ? "한 번도 뚫리지 않았어요!" : $"{_breaches}번 뚫리고도 해냈어요!");
            if (_gm.Database.GetTier(r.Stage + 1) > _gm.Database.GetTier(r.Stage))
            {
                SetRow(n++, $"해변이 넓어져요!  {_gm.Database.GetTide(r.Stage + 1).Title}");
                SetRow(n++, "새 일꾼 셋이 찾아와요!");
            }
            for (int i = n; i < MaxRows; i++) _rows[i].gameObject.SetActive(false);

            float delay = UiTheme.Enter + n * RowStagger;
            UiMotion.On(_rewardRow).Show(delay);
            _reward = r.Reward;
            _rewardText.text = "+0";
            _rewardT = -(delay + UiTheme.Enter) / RewardCountSec;
        }

        private void SetRow(int i, string text)
        {
            _rows[i].text = text;
            UiMotion.On(_rows[i]).Show(UiTheme.Enter + i * RowStagger);
        }

        private void Update()
        {
            if (_result == null || !_result.activeSelf || _rewardT >= 1f) return;
            _rewardT += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / RewardCountSec;
            if (_rewardT <= 0f) return;
            float p = Mathf.Clamp01(_rewardT);
            _rewardText.text = "+" + NumberFormat.Format(_reward * (1f - (1f - p) * (1f - p)));
            if (p < 1f) return;
            UiMotion.On(_rewardRow).Punch(0.22f);
            _gm.AudioManager.PlayGlass();
        }

        public void ToggleSettings()
        {
            _resetConfirm.SetActive(false);
            bool open = !_settings.activeSelf;
            _settings.SetActive(open);
            _gm.SetPaused(open);
            if (!open) return;
            string who = SessionContext.Auth?.Email ?? "게스트";
            _settingsInfo.text = string.IsNullOrEmpty(_gm.SaveStatusText) ? who : $"{who}  |  {_gm.SaveStatusText}";
            _settingsCard.Show();
        }

        private GameObject CreateModal(string name, Transform root, Vector2 size, string title, out UiMotion card, out TextMeshProUGUI titleText)
        {
            var overlay = UiBuilderHelper.CreatePanel(name, root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiTheme.Dim, false);
            var cardRt = UiBuilderHelper.CreatePanel("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size * -0.5f, size * 0.5f, UiTheme.Paper);
            card = UiMotion.On(cardRt);
            titleText = UiBuilderHelper.CreateText("Title", cardRt, title, _font, UiTheme.Title, UiTheme.Ink);
            UiBuilderHelper.SetRect(titleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -52), new Vector2(-32, 56));
            return overlay.gameObject;
        }

        private Button AddButton(Transform card, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color face, Color ink, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton(name, card, label, _font, UiTheme.Body, face, ink, onClick);
            UiBuilderHelper.SetRect(btn.GetComponent<RectTransform>(), anchor, anchor, pos, size);
            return btn;
        }

        private void BuildResult(Transform root)
        {
            _result = CreateModal("ResultModal", root, new Vector2(560, 456), "", out _resultCard, out _resultTitle);
            var card = _resultCard.transform;
            for (int i = 0; i < MaxRows; i++)
            {
                var row = UiBuilderHelper.CreateText("Row" + i, card, "", _font, UiTheme.Body, UiTheme.Ink);
                UiBuilderHelper.SetRect(row.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -112 - i * 36), new Vector2(-48, 32));
                _rows.Add(row);
            }

            _rewardRow = new GameObject("RewardRow", typeof(RectTransform));
            _rewardRow.transform.SetParent(card, false);
            UiBuilderHelper.SetRect((RectTransform)_rewardRow.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(320, 64));
            UiBuilderHelper.CreateIcon("sand", _rewardRow.transform, 52f, new Vector2(0.5f, 0.5f), new Vector2(-84f, 0f));
            _rewardText = UiBuilderHelper.CreateText("Reward", _rewardRow.transform, "+0", _font, UiTheme.Title, UiTheme.Sea, TextAlignmentOptions.MidlineLeft);
            _rewardText.rectTransform.offsetMin = new Vector2(112f, 0f);
            _rewardText.textWrappingMode = TextWrappingModes.NoWrap;

            var size = new Vector2(228, 60);
            AddButton(card, "NextStageBtn", "다음 스테이지", new Vector2(0.5f, 0), new Vector2(122, 56), size, UiTheme.Primary, UiTheme.Ink, () => _gm.ContinueToNextStage());
            AddButton(card, "OpenTreeBtn", "강화하기", new Vector2(0.5f, 0), new Vector2(-122, 56), size, UiTheme.PaperShade, UiTheme.Ink, () => _openTree());
            _result.SetActive(false);
        }

        private void BuildEnding(Transform root)
        {
            _ending = CreateModal("EndingModal", root, new Vector2(640, 384), "가장 큰 파도를 막았다!", out _endingCard, out _);
            var card = _endingCard.transform;
            var body = UiBuilderHelper.CreateText("Body", card, "작은 모래 더미가 바닷가 왕국이 되었어요.\n사촌동생이 활짝 웃어요!", _font, UiTheme.Heading, UiTheme.Ink);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 8), new Vector2(-48, 120));
            var size = new Vector2(228, 60);
            AddButton(card, "TitleBtn", "타이틀로", new Vector2(0.5f, 0), new Vector2(122, 56), size, UiTheme.Primary, UiTheme.Ink, () => _gm.ReturnToTitle());
            AddButton(card, "ContinueBtn", "계속 지키기", new Vector2(0.5f, 0), new Vector2(-122, 56), size, UiTheme.PaperShade, UiTheme.Ink, () => _gm.ContinueToNextStage());
            _ending.SetActive(false);
        }

        private void BuildSettings(Transform root)
        {
            _settings = CreateModal("SettingsModal", root, new Vector2(464, 472), "잠깐 쉬기", out _settingsCard, out _);
            var card = _settingsCard.transform;
            var top = new Vector2(0.5f, 1f);
            var wide = new Vector2(368, 56);

            _settingsInfo = UiBuilderHelper.CreateText("Info", card, "", _font, UiTheme.Caption, UiTheme.InkSoft);
            UiBuilderHelper.SetRect(_settingsInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -96), new Vector2(-32, 24));

            AddButton(card, "CloseBtn", "계속하기", top, new Vector2(0, -148), wide, UiTheme.Primary, UiTheme.Ink, () =>
            {
                _settings.SetActive(false);
                _gm.SetPaused(false);
            });
            AddButton(card, "ToTitleBtn", "타이틀로", top, new Vector2(0, -212), wide, UiTheme.PaperShade, UiTheme.Ink, () => _gm.ReturnToTitle());
            AddButton(card, "ExportBtn", "세이브 복사", top, new Vector2(0, -276), wide, UiTheme.PaperShade, UiTheme.Ink, () =>
            {
                GUIUtility.systemCopyBuffer = SessionContext.Repository.ExportBase64(_gm.State.ToSaveData());
                _settingsInfo.text = "세이브를 클립보드에 복사했어요";
            });
            AddButton(card, "ImportBtn", "복사한 세이브 불러오기", top, new Vector2(0, -340), wide, UiTheme.PaperShade, UiTheme.Ink, () =>
            {
                var loaded = SessionContext.Repository.ImportBase64(GUIUtility.systemCopyBuffer);
                if (loaded != null)
                {
                    _settings.SetActive(false);
                    _gm.LoadFrom(loaded);
                    return;
                }
                _settingsInfo.text = "클립보드에 올바른 세이브가 없어요";
                UiMotion.On(_settingsInfo).Shake();
                _gm.AudioManager?.PlayError();
            });
            AddButton(card, "ResetBtn", "처음부터 다시하기", top, new Vector2(0, -412), wide, UiTheme.Danger, Color.white, () =>
            {
                _resetConfirm.SetActive(true);
                _resetConfirmCard.Show();
            });
            _settings.SetActive(false);
        }

        /// <summary>Wiping the save cannot be undone, so staying is the primary button.</summary>
        private void BuildResetConfirm(Transform root)
        {
            _resetConfirm = CreateModal("ResetConfirmModal", root, new Vector2(560, 316), "정말 처음부터 할까요?", out _resetConfirmCard, out _);
            var card = _resetConfirmCard.transform;

            var body = UiBuilderHelper.CreateText("Body", card, "스테이지, 모래, 일꾼, 강화가 모두 사라져요.\n지운 진행은 되돌릴 수 없어요.", _font, UiTheme.Body, UiTheme.Ink);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 14), new Vector2(-48, 72));

            AddButton(card, "ResetCancelBtn", "그만두기", new Vector2(0.5f, 0), new Vector2(122, 56), new Vector2(228, 60), UiTheme.Primary, UiTheme.Ink, () => _resetConfirm.SetActive(false));
            AddButton(card, "ResetConfirmBtn", "모두 지우기", new Vector2(0.5f, 0), new Vector2(-122, 56), new Vector2(228, 60), UiTheme.Danger, Color.white, () =>
            {
                _resetConfirm.SetActive(false);
                _settings.SetActive(false);
                _gm.ResetSaveCompletely();
            });
            _resetConfirm.SetActive(false);
        }
    }
}
