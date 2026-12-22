using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>The column on the right: three jobs, each with the newest two workers to hire.</summary>
    internal sealed class WorkerShopView
    {
        private const float Width = 312f;
        private const float CardHeight = 174f;
        private const int RowsPerJob = 2;
        private static readonly string[] JobNames = { "모래 모으기", "벽 쌓기", "물 긷기" };
        private static readonly string[] JobIcons = { "sand", "wall", "water" };
        private static readonly int[] Amounts = { 1, 10, 0 };   // 0 = as many as possible
        private static readonly string[] AmountNames = { "1명", "10명", "최대" };

        private sealed class Row
        {
            public Button Button;
            public Image Face;
            public Image Badge;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Gain;
            public TextMeshProUGUI Cost;
            public WorkerData Worker;
            public int Count = 1;
        }

        private readonly GameManager _gm;
        private readonly TMP_FontAsset _font;
        private readonly TextMeshProUGUI[] _rates = new TextMeshProUGUI[3];
        private readonly Row[] _rows = new Row[3 * RowsPerJob];
        private readonly Button[] _amountButtons = new Button[3];
        private int _amount;

        public WorkerShopView(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            var column = new GameObject("WorkerShop", typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(root, false);
            column.anchorMin = column.anchorMax = column.pivot = new Vector2(1f, 1f);
            column.anchoredPosition = new Vector2(-16f, -76f);
            column.sizeDelta = new Vector2(Width, 44f + 3f * (CardHeight + 8f));

            for (int i = 0; i < 3; i++)
            {
                int pick = i;
                var b = UiBuilderHelper.CreateButton("Amount" + i, column, AmountNames[i], font, UiTheme.Caption, UiTheme.PaperShade, UiTheme.Ink, () => SetAmount(pick));
                UiBuilderHelper.SetRect(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f + i * 106f, -19f), new Vector2(100f, 38f));
                _amountButtons[i] = b;
            }
            for (int job = 0; job < 3; job++) BuildCard(column, job);
            SetAmount(0);
        }

        private void BuildCard(Transform column, int job)
        {
            float top = -44f - job * (CardHeight + 8f);
            var card = UiBuilderHelper.CreatePanel("Job" + job, column, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - CardHeight), new Vector2(0, top), UiTheme.Paper);
            UiBuilderHelper.CreateIcon(JobIcons[job], card, 28f, new Vector2(0f, 1f), new Vector2(26f, -22f));
            var name = UiBuilderHelper.CreateText("Name", card, JobNames[job], _font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(15, -22), new Vector2(-62, 28));
            _rates[job] = UiBuilderHelper.CreateText("Rate", card, "", _font, UiTheme.Body, UiTheme.Sea, TextAlignmentOptions.MidlineRight);
            _rates[job].textWrappingMode = TextWrappingModes.NoWrap;
            UiBuilderHelper.SetRect(_rates[job].rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -22), new Vector2(-32, 28));

            for (int r = 0; r < RowsPerJob; r++) _rows[job * RowsPerJob + r] = BuildRow(card, -70f - r * 64f);
        }

        private Row BuildRow(Transform card, float y)
        {
            var row = new Row();
            row.Button = UiBuilderHelper.CreateButton("Hire", card, "", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, () => Hire(row), false);
            UiBuilderHelper.SetRect(row.Button.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y), new Vector2(-20, 60));
            row.Face = row.Button.GetComponent<Image>();

            var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(row.Button.transform, false);
            UiBuilderHelper.SetRect((RectTransform)badge.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(15, 3), new Vector2(10, 36));
            row.Badge = badge.GetComponent<Image>();
            row.Badge.sprite = UiShapes.Pill;
            row.Badge.type = Image.Type.Sliced;
            row.Badge.raycastTarget = false;

            row.Name = Line(row.Button.transform, "Name", UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineLeft, 14f, 28f, -12f);
            row.Gain = Line(row.Button.transform, "Gain", UiTheme.Caption, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft, -9f, 28f, -12f);
            row.Cost = Line(row.Button.transform, "Cost", UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineRight, 14f, 28f, -14f);
            return row;
        }

        private TextMeshProUGUI Line(Transform parent, string name, float size, Color color, TextAlignmentOptions align, float y, float left, float right)
        {
            var t = UiBuilderHelper.CreateText(name, parent, "", _font, size, color, align);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            t.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            t.rectTransform.offsetMin = new Vector2(left, y - 12f);
            t.rectTransform.offsetMax = new Vector2(right, y + 12f);
            return t;
        }

        private void SetAmount(int index)
        {
            _amount = index;
            for (int i = 0; i < _amountButtons.Length; i++)
                _amountButtons[i].GetComponent<Image>().color = i == index ? UiTheme.Primary : UiTheme.PaperShade;
            if (_gm.Economy != null) Refresh();
        }

        private void Hire(Row row)
        {
            if (row.Worker == null) return;
            if (_gm.Economy.TryHire(row.Worker.Id, row.Count))
            {
                UiMotion.On(row.Button).Punch(0.08f);
                Refresh();
            }
            else UiMotion.On(row.Button).Shake();
        }

        /// <summary>Which workers are on the shelf changes only with the stage.</summary>
        public void Restock()
        {
            for (int job = 0; job < 3; job++)
            {
                int slot = 0;
                foreach (var w in _gm.Database.Workers)
                    if ((int)w.Job == job && _gm.Economy.IsHireable(w) && slot < RowsPerJob) _rows[job * RowsPerJob + slot++].Worker = w;
                for (; slot < RowsPerJob; slot++) _rows[job * RowsPerJob + slot].Worker = null;
            }
            Refresh();
        }

        public void Refresh()
        {
            var eco = _gm.Economy;
            _rates[0].text = "+" + NumberFormat.FormatSmall(eco.GatherPerSec) + "/초";
            _rates[1].text = "+" + NumberFormat.FormatSmall(eco.BuildPerSec) + "/초";
            _rates[2].text = "단단함 " + NumberFormat.FormatMult(eco.Hardness);

            for (int i = 0; i < _rows.Length; i++) RefreshRow(_rows[i], i);
        }

        private void RefreshRow(Row row, int index)
        {
            var w = row.Worker;
            row.Button.interactable = w != null;
            row.Badge.enabled = w != null;
            if (w == null)
            {
                row.Face.color = UiTheme.PaperShade;
                row.Name.text = "";
                row.Cost.text = "";
                row.Gain.text = "스테이지 3에서 새 일꾼이 와요";
                return;
            }

            var eco = _gm.Economy;
            int owned = _gm.State.GetWorkerCount(w.Id);
            row.Count = Amounts[_amount] > 0 ? Amounts[_amount] : Math.Max(1, eco.GetMaxAffordable(w));
            double cost = eco.GetHireCost(w, row.Count);
            bool can = _gm.State.Sand >= cost;
            double gain = eco.GetWorkerOutput(w, owned + row.Count) - eco.GetWorkerOutput(w, owned);
            int next = GameBalanceFormulas.GetNextMilestone(_gm.Database.Balance, owned);

            row.Face.color = can ? UiTheme.Paper : UiTheme.PaperShade;
            row.Badge.color = UiTheme.Hex(w.ShirtHex);
            row.Name.text = owned > 0 ? $"{w.DisplayName} <color=#5E6B75>{owned:N0}</color>" : w.DisplayName;
            string plus = (w.Job == WorkerJob.Water ? "단단함 +" : "+") + (gain < 10.0 ? gain.ToString("0.##") : NumberFormat.Format(gain)) + (w.Job == WorkerJob.Water ? "" : "/초");
            row.Gain.text = next > 0 ? $"{plus}  <color=#1F7A9C>{next}명이면 x2</color>" : plus;
            row.Cost.text = NumberFormat.Format(cost);
            row.Cost.color = can ? UiTheme.Ink : UiTheme.DangerInk;
        }
    }
}
