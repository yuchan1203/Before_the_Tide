using System;
using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// One upgrade as a paper tile on sand. Owned = gold, buyable = bright paper with a sea-blue price,
    /// too expensive = faded with a red price, locked = sand with a padlock.
    /// </summary>
    internal sealed class SkillTreeNodeView
    {
        // Drawn inside the zoomed tree: 22 lands above the 16 px floor at the default zoom
        private const float NodeText = 22f;

        private static readonly Color LineOwned = UiTheme.GoldSand;
        private static readonly Color LineOpen = UiTheme.Paper;
        private static readonly Color LineLocked = UiTheme.Hex("#CDB07A");
        private static readonly Color FaceLocked = UiTheme.Hex("#DCC391");

        public UpgradeData Data { get; }
        public RectTransform RectTransform { get; }
        public SkillNodeState State { get; private set; }

        private readonly Image _face;
        private readonly Image _icon;
        private readonly Sprite _normalIcon;
        private readonly TextMeshProUGUI _level;
        private readonly Image _chip;
        private readonly TextMeshProUGUI _cost;
        private readonly Image _line;
        private readonly UiMotion _motion;
        private bool _shownOnce;

        private SkillTreeNodeView(UpgradeData data, RectTransform rt, Image face, Image icon, Sprite normalIcon, TextMeshProUGUI level, Image chip, TextMeshProUGUI cost, Image line)
        {
            Data = data;
            RectTransform = rt;
            _face = face;
            _icon = icon;
            _normalIcon = normalIcon;
            _level = level;
            _chip = chip;
            _cost = cost;
            _line = line;
            _motion = UiMotion.On(rt);
        }

        public static SkillTreeNodeView Create(
            UpgradeData data,
            UpgradeData parentData,
            Transform nodesLayer,
            Transform linesLayer,
            VisualAssetCatalogSO catalog,
            TMP_FontAsset font,
            SkillTreeController owner,
            Action<string> onClick)
        {
            Image line = parentData != null
                ? CreateConnectorLine(linesLayer, new Vector2(parentData.TreeX, parentData.TreeY), new Vector2(data.TreeX, data.TreeY))
                : null;

            float size = data.Id == "core_seed" ? 108f : 92f;
            string id = data.Id;
            var btn = UiBuilderHelper.CreateButton("Node_" + id, nodesLayer, "", font, NodeText, UiTheme.Paper, UiTheme.Ink, () => onClick?.Invoke(id), false);
            var rt = btn.GetComponent<RectTransform>();
            UiBuilderHelper.SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(data.TreeX, data.TreeY), new Vector2(size, size));

            bool leveled = data.MaxLevel > 1;
            Sprite normalIcon = ResolveNodeIcon(catalog, data);
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(btn.transform, false);
            float iconSize = size * (leveled ? 0.52f : 0.62f);
            UiBuilderHelper.SetRect((RectTransform)iconGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, leveled ? 14f : 4f), new Vector2(iconSize, iconSize));
            var icon = iconGo.GetComponent<Image>();
            icon.sprite = normalIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var level = btn.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            level.textWrappingMode = TextWrappingModes.NoWrap;
            UiBuilderHelper.SetRect(level.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 21f), new Vector2(0f, 24f));

            var chipGo = new GameObject("CostChip", typeof(RectTransform), typeof(Image));
            chipGo.transform.SetParent(btn.transform, false);
            UiBuilderHelper.SetRect((RectTransform)chipGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(80f, 32f));
            var chip = chipGo.GetComponent<Image>();
            chip.sprite = UiShapes.Pill;
            chip.type = Image.Type.Sliced;
            chip.raycastTarget = false;
            UiBuilderHelper.CreateIcon("glass", chipGo.transform, 22f, new Vector2(0f, 0.5f), new Vector2(17f, 0f));
            var cost = UiBuilderHelper.CreateText("Cost", chipGo.transform, "", font, NodeText, Color.white);
            cost.rectTransform.offsetMin = new Vector2(26f, 0f);
            cost.rectTransform.offsetMax = new Vector2(-4f, 0f);
            cost.textWrappingMode = TextWrappingModes.NoWrap;

            var proxy = btn.gameObject.AddComponent<SkillNodeHoverProxy>();
            proxy.Data = data;
            proxy.Owner = owner;
            return new SkillTreeNodeView(data, rt, btn.GetComponent<Image>(), icon, normalIcon, level, chip, cost, line);
        }

        public void PlayBought() => _motion.Punch(0.26f);
        public void PlayRefused() => _motion.Shake();

        public void ApplyVisualState(SkillNodeState state, int level, int cost, bool isTeaserPadlock, Sprite lockSprite, bool animateNew)
        {
            State = state;
            bool visible = state != SkillNodeState.Hidden || isTeaserPadlock;
            bool wasVisible = _shownOnce && RectTransform.gameObject.activeSelf;
            RectTransform.gameObject.SetActive(visible);
            if (_line != null)
            {
                _line.gameObject.SetActive(visible);
                _line.color = state == SkillNodeState.Completed || level > 0 ? LineOwned
                    : state == SkillNodeState.Purchasable ? LineOpen : LineLocked;
            }
            _shownOnce = true;
            if (!visible) return;
            if (animateNew && !wasVisible) _motion.Show(0.12f);

            bool locked = isTeaserPadlock || (state == SkillNodeState.Locked && cost <= 0);
            bool completed = state == SkillNodeState.Completed;
            bool buyable = state == SkillNodeState.Purchasable;

            _face.color = locked ? FaceLocked : completed ? UiTheme.GoldSand : buyable ? UiTheme.Paper : UiTheme.PaperShade;
            _icon.sprite = locked && lockSprite != null ? lockSprite : _normalIcon;
            _icon.color = new Color(1f, 1f, 1f, locked ? 0.55f : completed || buyable ? 1f : 0.72f);
            _level.text = locked || Data.MaxLevel <= 1 ? "" : $"{level}/{Data.MaxLevel}";

            bool showCost = !locked && !completed && cost > 0;
            _chip.gameObject.SetActive(showCost);
            if (!showCost) return;
            _chip.color = buyable ? UiTheme.Sea : UiTheme.Paper;
            _cost.color = buyable ? Color.white : UiTheme.DangerInk;
            _cost.text = cost.ToString();
        }

        private static Image CreateConnectorLine(Transform linesLayer, Vector2 a, Vector2 b)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(linesLayer, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = LineLocked;

            Vector2 dir = b - a;
            var rt = go.GetComponent<RectTransform>();
            UiBuilderHelper.SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), (a + b) * 0.5f, new Vector2(dir.magnitude, 8f));
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            return img;
        }

        private static Sprite ResolveNodeIcon(VisualAssetCatalogSO cat, UpgradeData u)
        {
            if (cat == null || u == null) return null;
            string iconId = MapUpgradeToIconId(u);
            var sp = cat.GetIcon(iconId);
            return sp != null ? sp : cat.GetIcon("glass");
        }

        private static string MapUpgradeToIconId(UpgradeData u)
        {
            if (!string.IsNullOrEmpty(u.TargetId))
                return u.TargetId;

            switch (u.Id)
            {
                case "core_seed": return "core_seed";
                case "unlock_water_wall": return "wall";
                case "wet_sand_secret": return "wet_sand";
                case "foundation": return "foundation";
                case "strong_hands": return "hands";
                case "unlock_hold_dig": return "hold_dig";
                case "unlock_drag_build": return "drag_build";
                case "early_start": return "early_start";
                case "unlock_helpers": return "helpers";
                case "neighbor_friends": return "friends";
                case "spectator_rumor": return "rumor";
                case "unlock_equipment": return "equipment";
                case "skill_rapid_tamp": return "repair";
                case "core_shield": return "shield";
                case "long_ebb": return "ebb_clock";
                case "deep_trench": return "trench";
                case "fast_drain": return "drain";
                case "strong_wall": return "seawall";
                case "unlock_shells": return "shell";
                case "unlock_sweep": return "sweep";
                case "shell_eye": return "eye";
                case "sweep_radius": return "sweep";
                case "unlock_fever": return "bolt";
                case "skill_wave_breaker": return "wave_breaker";
                case "read_sea": return "wave";
                case "unlock_call_wave": return "call_wave";
                case "sea_glass_lens": return "lens";
                case "lucky_bottle": return "bottle";
                default: return u.IsActionUnlock ? "bolt" : "glass";
            }
        }
    }
}
