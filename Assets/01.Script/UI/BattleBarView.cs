using BeforeTheTide.Core;
using BeforeTheTide.Defense;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>The question of the whole game at a glance: my wall against the next wave, on one scale.</summary>
    internal sealed class BattleBarView
    {
        private readonly GameManager _gm;
        private readonly TextMeshProUGUI _stage;
        private readonly TextMeshProUGUI _wave;
        private readonly TextMeshProUGUI _wallValue;
        private readonly TextMeshProUGUI _waveValue;
        private readonly Image _wallFill;
        private readonly Image _waveFill;
        private readonly Image _timeFill;
        private readonly GameObject _brace;
        private readonly Image _braceFill;
        private readonly UiMotion _braceMotion;
        private float _wallShown;
        private float _waveShown;

        public BattleBarView(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            var card = UiBuilderHelper.CreatePanel("BattleBar", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-236, -148), new Vector2(236, -16), UiTheme.Paper);
            card.anchoredPosition += new Vector2(-90f, 0f);

            _stage = Text(card, "Stage", font, UiTheme.Ink, TextAlignmentOptions.MidlineLeft, -22f, 18f, -18f);
            _wave = Text(card, "Wave", font, UiTheme.Ink, TextAlignmentOptions.MidlineRight, -22f, 18f, -18f);
            _wallFill = Bar(card, font, "내 벽", UiTheme.GoldSand, -52f, out _wallValue);
            _waveFill = Bar(card, font, "파도", UiTheme.Sea, -82f, out _waveValue);

            _timeFill = UiBuilderHelper.CreateBar("TimeBar", card, UiTheme.PaperShade, UiTheme.SeaLight, out var time);
            UiBuilderHelper.SetRect(time, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -109), new Vector2(-36, 10));

            var brace = UiBuilderHelper.CreatePanel("BracePrompt", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-300, 40), new Vector2(120, 132), UiTheme.Paper);
            brace.GetComponent<Image>().raycastTarget = false;
            _brace = brace.gameObject;
            var prompt = UiBuilderHelper.CreateText("Text", brace, "마구 눌러서 벽을 떠받쳐요!", font, UiTheme.Heading, UiTheme.DangerInk);
            UiBuilderHelper.SetRect(prompt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -32), new Vector2(-24, 36));
            _braceFill = UiBuilderHelper.CreateBar("BraceBar", brace, UiTheme.PaperShade, UiTheme.Primary, out var track);
            UiBuilderHelper.SetRect(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 28), new Vector2(-40, 18));
            _braceMotion = UiMotion.On(brace);
            _brace.SetActive(false);
        }

        private static TextMeshProUGUI Text(Transform card, string name, TMP_FontAsset font, Color color, TextAlignmentOptions align, float y, float left, float right)
        {
            var t = UiBuilderHelper.CreateText(name, card, "", font, UiTheme.Body, color, align);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.anchorMin = new Vector2(0, 1);
            t.rectTransform.anchorMax = new Vector2(1, 1);
            t.rectTransform.offsetMin = new Vector2(left, y - 14f);
            t.rectTransform.offsetMax = new Vector2(right, y + 14f);
            return t;
        }

        private static Image Bar(Transform card, TMP_FontAsset font, string label, Color color, float y, out TextMeshProUGUI value)
        {
            Text(card, label, font, UiTheme.Ink, TextAlignmentOptions.MidlineLeft, y, 18f, 0f).text = label;
            value = Text(card, label + "Value", font, UiTheme.Ink, TextAlignmentOptions.MidlineRight, y, 0f, -18f);
            var fill = UiBuilderHelper.CreateBar(label + "Bar", card, UiTheme.PaperShade, color, out var track);
            track.anchorMin = new Vector2(0, 1);
            track.anchorMax = new Vector2(1, 1);
            track.offsetMin = new Vector2(76f, y - 9f);
            track.offsetMax = new Vector2(-104f, y + 9f);
            return fill;
        }

        /// <summary>Words change a few times a second; bars move every frame.</summary>
        public void RefreshText()
        {
            var d = _gm.Defense;
            _stage.text = $"스테이지 {_gm.State.Stage}  <size={UiTheme.Caption}><color=#5E6B75>{_gm.Database.GetTide(_gm.State.Stage).Title}</color></size>";
            _wave.text = d.IsFinalWave ? $"<color=#C9352A>큰 파도 {d.Wave}/{d.TotalWaves}</color>" : $"파도 {d.Wave}/{d.TotalWaves}";
            _wallValue.text = NumberFormat.Format(d.BracedWallPower);
            _wallValue.color = d.BracedWallPower >= d.WavePower ? UiTheme.Good : UiTheme.DangerInk;
            _waveValue.text = NumberFormat.Format(d.WavePower);
        }

        public void Tick(float dt)
        {
            var d = _gm.Defense;
            double wave = d.WavePower;
            double scale = System.Math.Max(wave * 1.25, d.BracedWallPower);
            float ease = 1f - Mathf.Exp(-10f * dt);
            _wallShown = Mathf.Lerp(_wallShown, (float)(d.BracedWallPower / scale), ease);
            _waveShown = Mathf.Lerp(_waveShown, (float)((d.Phase == TidePhase.Surge ? d.Pressure : wave) / scale), ease);
            UiBuilderHelper.SetBar(_wallFill, _wallShown);
            UiBuilderHelper.SetBar(_waveFill, _waveShown);
            UiBuilderHelper.SetBar(_timeFill, d.Phase == TidePhase.Calm ? d.PhaseProgress : 1f);
            _timeFill.color = d.Phase == TidePhase.Calm ? UiTheme.SeaLight : UiTheme.Danger;

            bool surge = d.Phase == TidePhase.Surge;
            if (surge != _brace.activeSelf)
            {
                if (surge) _braceMotion.Show();
                else _brace.SetActive(false);
            }
            if (surge) UiBuilderHelper.SetBar(_braceFill, (float)(d.Brace / d.BraceMax));
        }

        public void PunchBrace() => _braceMotion.Punch(0.05f);
    }
}
