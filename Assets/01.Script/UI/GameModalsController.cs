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
        private GameManager _gm;
        private TMP_FontAsset _font;

        private GameObject _settlementModal;
        private TextMeshProUGUI _settlementTitleText;
        private TextMeshProUGUI _settlementLinesText;
        private TextMeshProUGUI _settlementGlassText;
        private Button _settlementNextBtn;
        private TextMeshProUGUI _settlementNextLabel;

        private GameObject _endingModal;

        private GameObject _settingsModal;
        private TextMeshProUGUI _settingsSaveInfo;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            BuildSettlementModal(root);
            BuildEndingModal(root);
            BuildSettingsModal(root);
        }

        public void CloseRunModals()
        {
            _settlementModal?.SetActive(false);
            _endingModal?.SetActive(false);
        }

        public void OpenSettlement(SettlementSummary s)
        {
            _settlementModal.SetActive(true);
            if (s.Victory)
            {
                _settlementTitleText.text = $"스테이지 {s.StageNumber} 방어 성공!";
                _settlementTitleText.color = UiBuilderHelper.GoodGreen;
                string expand = s.MapExpanded ? $"\n<color=#E8483B>[맵 확장!] {_gm.Database.GetBeachTierName(s.NewBeachTier)} 해금!</color>" : "";
                int sec = Mathf.RoundToInt(s.SurvivedSec);
                _settlementLinesText.text =
                    $"버틴 시간: {sec}초 | 막아낸 파도: {s.WavesCleared} / {s.TotalWaves}\n" +
                    $"생존 구조물: {s.SurvivingCount}개 | 승리 보너스 x1.5{expand}";
                _settlementNextLabel.text = s.IsGreatTideEnding ? "다시 보기" : "다음 스테이지";
            }
            else
            {
                _settlementTitleText.text = "본성이 무너졌어요!";
                _settlementTitleText.color = UiBuilderHelper.BucketRed;
                int sec = Mathf.RoundToInt(s.SurvivedSec);
                _settlementLinesText.text =
                    $"스테이지 {s.StageNumber} | 버틴 시간: {sec}초 ({s.WavesCleared}/{s.TotalWaves} 파도)\n" +
                    $"유리조개로 강화하고 스테이지 {s.StageNumber}에 다시 도전해요!";
                _settlementNextLabel.text = $"S{s.StageNumber} 다시 도전";
            }
            _settlementGlassText.text = $"유리조개 +{s.SeaGlassEarned} 획득!";
            _gm.AudioManager?.PlayGlass();
        }

        private static string FormatGrowthDelta(int start, int end)
        {
            int d = end - start;
            string sign = d > 0 ? $" (+{d})" : (d < 0 ? $" ({d})" : "");
            return $"{start} -> {end}{sign}";
        }

        public void OpenEnding()
        {
            _endingModal?.SetActive(true);
        }

        public void ToggleSettings()
        {
            if (_settingsModal == null) return;
            bool next = !_settingsModal.activeSelf;
            _settingsModal.SetActive(next);
            _gm.SetPaused(next);
            if (next) _settingsSaveInfo.text = $"{SessionContext.Auth?.Email ?? "게스트"} | {_gm.SaveStatusText}";
        }

        private void BuildSettlementModal(Transform root)
        {
            _settlementModal = UiBuilderHelper.CreatePanel("SettlementModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settlementModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-300, -215), new Vector2(300, 215), UiBuilderHelper.CreamSolid, true);

            _settlementTitleText = UiBuilderHelper.CreateText("Title", card, "정산", _font, 32f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_settlementTitleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(0, 48));

            _settlementLinesText = UiBuilderHelper.CreateText("Lines", card, "", _font, 19f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_settlementLinesText.rectTransform, new Vector2(0, 0.30f), new Vector2(1, 0.78f), new Vector2(0, 0), new Vector2(-48, 0));

            _settlementGlassText = UiBuilderHelper.CreateText("GlassGain", card, "", _font, 28f, UiBuilderHelper.DeepOcean);
            UiBuilderHelper.SetRect(_settlementGlassText.rectTransform, new Vector2(0, 0.19f), new Vector2(1, 0.33f), Vector2.zero, Vector2.zero);

            var treeBtn = UiBuilderHelper.CreateButton("OpenTreeBtn", card, "스킬 트리로", _font, 21f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                _settlementModal.SetActive(false);
                _gm.ReturnToSkillTree();
            });
            UiBuilderHelper.SetRect(treeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 42), new Vector2(210, 52));

            _settlementNextBtn = UiBuilderHelper.CreateButton("NextStageBtn", card, "다음 스테이지", _font, 21f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _settlementModal.SetActive(false);
                _gm.StartNextTideFromShop();
            });
            _settlementNextLabel = _settlementNextBtn.GetComponentInChildren<TextMeshProUGUI>();
            UiBuilderHelper.SetRect(_settlementNextBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(115, 42), new Vector2(210, 52));

            _settlementModal.SetActive(false);
        }

        private void BuildEndingModal(Transform root)
        {
            _endingModal = UiBuilderHelper.CreatePanel("EndingModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.06f, 0.08f, 0.18f, 0.72f), false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _endingModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -185), new Vector2(330, 185), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("EndTitle", card, "최후의 대조수 방어 성공!", _font, 36f, UiBuilderHelper.BucketRed);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 0.65f), new Vector2(1, 0.96f), Vector2.zero, Vector2.zero);

            var body = UiBuilderHelper.CreateText("EndBody", card, "10스테이지 대조수를 버텨냈어요!\n작은 모래 더미가 등대와 성문이 있는\n빛나는 해변 왕국이 되었어요.", _font, 21f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.25f), new Vector2(1, 0.66f), Vector2.zero, new Vector2(-40, 0));

            var contBtn = UiBuilderHelper.CreateButton("ContinueBtn", card, "스킬 트리로", _font, 21f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _endingModal.SetActive(false);
                _gm.OpenSkillTree();
            });
            UiBuilderHelper.SetRect(contBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 44), new Vector2(200, 50));

            var titleBtn = UiBuilderHelper.CreateButton("TitleBtn", card, "타이틀로", _font, 21f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(115, 44), new Vector2(160, 50));

            _endingModal.SetActive(false);
        }

        private void BuildSettingsModal(Transform root)
        {
            _settingsModal = UiBuilderHelper.CreatePanel("SettingsModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settingsModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-245, -195), new Vector2(245, 195), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("Title", card, "설정", _font, 28f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(0, 42));

            _settingsSaveInfo = UiBuilderHelper.CreateText("SaveInfo", card, "", _font, 15f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(_settingsSaveInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -68), new Vector2(0, 26));

            var exportBtn = UiBuilderHelper.CreateButton("ExportBtn", card, "세이브 복사 (내보내기)", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                GUIUtility.systemCopyBuffer = SessionContext.Repository.ExportBase64(_gm.State.ToSaveData());
                _settingsSaveInfo.text = "클립보드에 저장 문자열 복사 완료!";
            });
            UiBuilderHelper.SetRect(exportBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(320, 44));

            var importBtn = UiBuilderHelper.CreateButton("ImportBtn", card, "클립보드 불러오기", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                var loaded = SessionContext.Repository.ImportBase64(GUIUtility.systemCopyBuffer);
                if (loaded != null) { _gm.State.LoadFromSaveData(loaded); _settingsModal.SetActive(false); _gm.StartRun(); }
                else _settingsSaveInfo.text = "올바른 세이브 문자열이 아닙니다.";
            });
            UiBuilderHelper.SetRect(importBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 44));

            var resetBtn = UiBuilderHelper.CreateButton("ResetBtn", card, "처음부터 다시하기", _font, 18f, UiBuilderHelper.BucketRed, Color.white, () => { _settingsModal.SetActive(false); _gm.ResetSaveCompletely(); });
            UiBuilderHelper.SetRect(resetBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -222), new Vector2(320, 44));

            var titleBtn = UiBuilderHelper.CreateButton("ToTitleBtn", card, "타이틀로", _font, 18f, UiBuilderHelper.DeepOcean, Color.white, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-88, 38), new Vector2(150, 44));

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", card, "닫기", _font, 18f, UiBuilderHelper.GoodGreen, Color.white, () => { _settingsModal.SetActive(false); _gm.SetPaused(false); });
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(88, 38), new Vector2(150, 44));

            _settingsModal.SetActive(false);
        }
    }
}
