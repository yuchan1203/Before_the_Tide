using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Prestige;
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
        private const float GlassCountSec = 0.7f;

        private GameManager _gm;
        private TMP_FontAsset _font;

        private GameObject _settlement;
        private UiMotion _settlementCard;
        private TextMeshProUGUI _settlementTitle;
        private readonly List<TextMeshProUGUI> _rows = new List<TextMeshProUGUI>(MaxRows);
        private GameObject _glassRow;
        private TextMeshProUGUI _glassText;
        private TextMeshProUGUI _nextLabel;
        private int _glassTarget;
        private int _glassShown;
        private float _glassT = -1f;

        private GameObject _ending;
        private UiMotion _endingCard;

        private GameObject _settings;
        private UiMotion _settingsCard;
        private TextMeshProUGUI _settingsInfo;

        private GameObject _resetConfirm;
        private UiMotion _resetConfirmCard;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;
            BuildSettlement(root);
            BuildEnding(root);
            BuildSettings(root);
            BuildResetConfirm(root);
        }

        public void CloseRunModals()
        {
            _settlement?.SetActive(false);
            _ending?.SetActive(false);
        }

        public void OpenSettlement(SettlementSummary s)
        {
            _settlement.SetActive(true);
            _settlementCard.Show();

            int sec = Mathf.RoundToInt(s.SurvivedSec);
            int n = 0;
            if (s.Victory)
            {
                _settlementTitle.text = $"스테이지 {s.StageNumber} 지켜 냈다!";
                _settlementTitle.color = UiTheme.Ink;
                SetRow(n++, $"막아 낸 파도  {s.WavesCleared}/{s.TotalWaves}");
                SetRow(n++, $"버틴 시간  {sec}초");
                SetRow(n++, $"남은 구조물  {s.SurvivingCount}개");
                if (s.MapExpanded) SetRow(n++, $"해변이 넓어졌어요!  {_gm.Database.GetBeachTierName(s.NewBeachTier)}");
                _nextLabel.text = s.IsGreatTideEnding ? "다시 보기" : "다음 스테이지";
            }
            else
            {
                _settlementTitle.text = "본성이 무너졌어요";
                _settlementTitle.color = UiTheme.DangerInk;
                SetRow(n++, $"막아 낸 파도  {s.WavesCleared}/{s.TotalWaves}");
                SetRow(n++, $"버틴 시간  {sec}초");
                SetRow(n++, "바다유리로 강해져서 다시 막아 봐요!");
                _nextLabel.text = "다시 도전";
            }
            for (int i = n; i < MaxRows; i++) _rows[i].gameObject.SetActive(false);

            float glassDelay = UiTheme.Enter + n * RowStagger;
            UiMotion.On(_glassRow).Show(glassDelay);
            _glassTarget = s.SeaGlassEarned;
            _glassShown = 0;
            _glassText.text = "+0";
            _glassT = -(glassDelay + UiTheme.Enter) / GlassCountSec;
        }

        private void SetRow(int i, string text)
        {
            _rows[i].text = text;
            UiMotion.On(_rows[i]).Show(UiTheme.Enter + i * RowStagger);
        }

        private void Update()
        {
            if (_settlement == null || !_settlement.activeSelf || _glassShown >= _glassTarget) return;
            _glassT += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / GlassCountSec;
            if (_glassT <= 0f) return;

            float p = Mathf.Clamp01(_glassT);
            int value = Mathf.CeilToInt(_glassTarget * (1f - (1f - p) * (1f - p)));
            if (value == _glassShown) return;
            _glassShown = value;
            _glassText.text = $"+{value}";
            if (value >= _glassTarget)
            {
                UiMotion.On(_glassRow).Punch(0.22f);
                _gm.AudioManager?.PlayGlass();
            }
        }

        public void OpenEnding()
        {
            _ending.SetActive(true);
            _endingCard.Show();
        }

        public void ToggleSettings()
        {
            if (_settings == null) return;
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

        private void BuildSettlement(Transform root)
        {
            _settlement = CreateModal("SettlementModal", root, new Vector2(560, 456), "", out _settlementCard, out _settlementTitle);
            var card = _settlementCard.transform;

            for (int i = 0; i < MaxRows; i++)
            {
                var row = UiBuilderHelper.CreateText("Row" + i, card, "", _font, UiTheme.Body, UiTheme.Ink);
                UiBuilderHelper.SetRect(row.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -112 - i * 36), new Vector2(-48, 32));
                _rows.Add(row);
            }

            _glassRow = new GameObject("GlassRow", typeof(RectTransform));
            _glassRow.transform.SetParent(card, false);
            UiBuilderHelper.SetRect((RectTransform)_glassRow.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(280, 64));
            UiBuilderHelper.CreateIcon("glass", _glassRow.transform, 52f, new Vector2(0.5f, 0.5f), new Vector2(-48f, 0f));
            _glassText = UiBuilderHelper.CreateText("Glass", _glassRow.transform, "+0", _font, UiTheme.Title, UiTheme.Sea, TextAlignmentOptions.MidlineLeft);
            _glassText.rectTransform.offsetMin = new Vector2(128f, 0f);
            _glassText.textWrappingMode = TextWrappingModes.NoWrap;

            // Spending glass is the loop, so the tree is the one primary button
            AddButton(card, "OpenTreeBtn", "강화하러 가기", new Vector2(0.5f, 0), new Vector2(122, 56), new Vector2(228, 60), UiTheme.Primary, UiTheme.Ink, () =>
            {
                _settlement.SetActive(false);
                _gm.ReturnToSkillTree();
            });
            var next = AddButton(card, "NextStageBtn", "다음 스테이지", new Vector2(0.5f, 0), new Vector2(-122, 56), new Vector2(228, 60), UiTheme.PaperShade, UiTheme.Ink, () =>
            {
                _settlement.SetActive(false);
                _gm.StartNextTideFromShop();
            });
            _nextLabel = next.GetComponentInChildren<TextMeshProUGUI>();
            _settlement.SetActive(false);
        }

        private void BuildEnding(Transform root)
        {
            _ending = CreateModal("EndingModal", root, new Vector2(640, 384), "대조수를 막아 냈다!", out _endingCard, out _);
            var card = _endingCard.transform;

            var body = UiBuilderHelper.CreateText("Body", card, "작은 모래 더미가 등대와 성문이 있는\n빛나는 해변 왕국이 되었어요.", _font, UiTheme.Heading, UiTheme.Ink);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 8), new Vector2(-48, 120));

            AddButton(card, "ContinueBtn", "강화하러 가기", new Vector2(0.5f, 0), new Vector2(122, 56), new Vector2(228, 60), UiTheme.Primary, UiTheme.Ink, () =>
            {
                _ending.SetActive(false);
                _gm.OpenSkillTree();
            });
            AddButton(card, "TitleBtn", "타이틀로", new Vector2(0.5f, 0), new Vector2(-122, 56), new Vector2(228, 60), UiTheme.PaperShade, UiTheme.Ink, () => _gm.ReturnToTitle());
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
                    _gm.State.LoadFromSaveData(loaded);
                    _settings.SetActive(false);
                    _gm.StartRun();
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

            var body = UiBuilderHelper.CreateText("Body", card, "스테이지, 바다유리, 강화가 모두 사라져요.\n지운 진행은 되돌릴 수 없어요.", _font, UiTheme.Body, UiTheme.Ink);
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
