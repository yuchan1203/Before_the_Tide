using System;
using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    internal sealed class SkillTreeNodeView
    {
        private static readonly Color LineGold = new Color(0.92f, 0.78f, 0.42f, 0.96f);
        private static readonly Color LineGreen = new Color(0.48f, 0.86f, 0.56f, 0.95f);
        private static readonly Color LineLocked = new Color(0.38f, 0.48f, 0.62f, 0.68f);
        private static readonly Color FallbackLockedColor = new Color(0.55f, 0.62f, 0.70f, 1f);
        private static readonly Color BadgeGreen = new Color(0.56f, 0.96f, 0.48f, 1f);
        private static readonly Color BadgeGold = new Color(0.99f, 0.85f, 0.38f, 1f);

        public UpgradeData Data { get; }
        public RectTransform RectTransform { get; }
        public SkillNodeState State { get; private set; }
        public bool IsPadlockLocked { get; private set; }

        private readonly Button _button;
        private readonly Image _frameImg;
        private readonly Image _iconImg;
        private readonly Sprite _normalIcon;
        private readonly TextMeshProUGUI _levelBadge;
        private readonly TextMeshProUGUI _cornerBadge;
        private readonly GameObject _ribbonGo;
        private readonly Image _ribbonImg;
        private readonly TextMeshProUGUI _ribbonCostText;
        private readonly Image _lineToParent;

        private SkillTreeNodeView(
            UpgradeData data,
            RectTransform rt,
            Button button,
            Image frameImg,
            Image iconImg,
            Sprite normalIcon,
            TextMeshProUGUI levelBadge,
            TextMeshProUGUI cornerBadge,
            GameObject ribbonGo,
            Image ribbonImg,
            TextMeshProUGUI ribbonCostText,
            Image lineToParent)
        {
            Data = data;
            RectTransform = rt;
            _button = button;
            _frameImg = frameImg;
            _iconImg = iconImg;
            _normalIcon = normalIcon;
            _levelBadge = levelBadge;
            _cornerBadge = cornerBadge;
            _ribbonGo = ribbonGo;
            _ribbonImg = ribbonImg;
            _ribbonCostText = ribbonCostText;
            _lineToParent = lineToParent;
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
            Image lineImg = parentData != null
                ? CreateConnectorLine(linesLayer, new Vector2(parentData.TreeX, parentData.TreeY), new Vector2(data.TreeX, data.TreeY))
                : null;

            float size = data.Id == "core_seed" ? 98f : (data.IsActionUnlock ? 90f : 84f);
            string capturedId = data.Id;

            var nodeGo = new GameObject($"Node_{data.Id}", typeof(RectTransform), typeof(Image), typeof(Button));
            nodeGo.transform.SetParent(nodesLayer, false);

            var rt = nodeGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(data.TreeX, data.TreeY);
            rt.sizeDelta = new Vector2(size, size);

            var frameImg = nodeGo.GetComponent<Image>();
            frameImg.preserveAspect = true;

            var btn = ConfigureNodeButton(nodeGo.GetComponent<Button>(), () => onClick?.Invoke(capturedId));
            Sprite normalIcon = ResolveNodeIcon(catalog, data);
            var iconImg = CreateIconImage(nodeGo.transform, size * 0.54f, normalIcon);

            var lvBadge = UiBuilderHelper.CreateText("LvBadge", nodeGo.transform, "", font, 12f, Color.white, TextAlignmentOptions.TopLeft, false);
            lvBadge.rectTransform.offsetMin = new Vector2(17f, 0f);
            lvBadge.rectTransform.offsetMax = new Vector2(-14f, -15f);

            var cornerBadge = UiBuilderHelper.CreateText("CornerBadge", nodeGo.transform, "", font, 13f, BadgeGold, TextAlignmentOptions.BottomRight, false);
            cornerBadge.rectTransform.offsetMin = new Vector2(14f, 16f);
            cornerBadge.rectTransform.offsetMax = new Vector2(-16f, 0f);

            CreateCostRibbon(nodeGo.transform, font, out var ribbonGo, out var ribbonImg, out var ribbonCostText);

            var proxy = nodeGo.AddComponent<SkillNodeHoverProxy>();
            proxy.Data = data;
            proxy.Owner = owner;

            return new SkillTreeNodeView(
                data, rt, btn, frameImg, iconImg, normalIcon,
                lvBadge, cornerBadge, ribbonGo, ribbonImg, ribbonCostText, lineImg);
        }

        public void ApplyVisualState(
            SkillNodeState state,
            int level,
            int cost,
            bool isTeaserPadlock,
            VisualAssetCatalogSO catalog,
            Sprite lockSprite)
        {
            State = state;
            bool visible = state != SkillNodeState.Hidden || isTeaserPadlock;
            _button.gameObject.SetActive(visible);
            UpdateConnectorLine(visible, state, level);
            if (!visible) return;

            IsPadlockLocked = isTeaserPadlock || (state == SkillNodeState.Locked && cost <= 0);

            if (IsPadlockLocked)
                ApplyPadlockVisual(catalog, lockSprite);
            else if (state == SkillNodeState.Completed)
                ApplyCompletedVisual(catalog, level);
            else if (state == SkillNodeState.Purchasable)
                ApplyPurchasableVisual(catalog, level, cost);
            else
                ApplyUnaffordableVisual(catalog, level, cost);

            RectTransform.localScale = Vector3.one;
        }

        public void ApplyPulseScale(float pulse)
        {
            if (State == SkillNodeState.Purchasable && RectTransform != null)
                RectTransform.localScale = Vector3.one * pulse;
        }

        private void UpdateConnectorLine(bool visible, SkillNodeState state, int level)
        {
            if (_lineToParent == null) return;
            _lineToParent.gameObject.SetActive(visible);
            if (!visible) return;

            if (state == SkillNodeState.Completed || level > 0)
                _lineToParent.color = LineGold;
            else if (state == SkillNodeState.Purchasable)
                _lineToParent.color = LineGreen;
            else
                _lineToParent.color = LineLocked;
        }

        private void ApplyPadlockVisual(VisualAssetCatalogSO cat, Sprite lockSprite)
        {
            SetFrame(cat != null ? cat.SkillNodeLocked : null, FallbackLockedColor);
            _iconImg.sprite = lockSprite != null ? lockSprite : _normalIcon;
            _iconImg.color = Color.white;
            _levelBadge.text = "";
            _cornerBadge.text = "";
            _ribbonGo.SetActive(false);
            _button.interactable = false;
        }

        private void ApplyCompletedVisual(VisualAssetCatalogSO cat, int level)
        {
            SetFrame(cat != null ? cat.SkillNodeCompleted : null, UiBuilderHelper.GoodGreen);
            _iconImg.sprite = _normalIcon;
            _iconImg.color = Color.white;
            _levelBadge.text = $"{level}/{Data.MaxLevel}";
            _levelBadge.color = Color.white;
            _cornerBadge.text = Data.MaxLevel > 1 ? "MAX" : "+";
            _cornerBadge.color = BadgeGreen;
            _ribbonGo.SetActive(false);
            _button.interactable = true;
        }

        private void ApplyPurchasableVisual(VisualAssetCatalogSO cat, int level, int cost)
        {
            SetFrame(cat != null ? cat.SkillNodePurchasable : null, UiBuilderHelper.GoodGreen);
            _iconImg.sprite = _normalIcon;
            _iconImg.color = Color.white;
            _levelBadge.text = $"{level}/{Data.MaxLevel}";
            _levelBadge.color = Color.white;
            _cornerBadge.text = "";
            ApplyCostRibbon(cost, cat != null ? cat.SkillRibbonGreen : null, UiBuilderHelper.GoodGreen);
            _button.interactable = true;
        }

        private void ApplyUnaffordableVisual(VisualAssetCatalogSO cat, int level, int cost)
        {
            SetFrame(cat != null ? cat.SkillNodeUnaffordable : null, UiBuilderHelper.BucketRed);
            _iconImg.sprite = _normalIcon;
            _iconImg.color = Color.white;
            _levelBadge.text = $"{level}/{Data.MaxLevel}";
            _levelBadge.color = Color.white;
            _cornerBadge.text = "";
            ApplyCostRibbon(cost, cat != null ? cat.SkillRibbonRed : null, UiBuilderHelper.BucketRed);
            _button.interactable = false;
        }

        private void SetFrame(Sprite sprite, Color fallbackColor)
        {
            if (sprite != null)
            {
                _frameImg.sprite = sprite;
                _frameImg.color = Color.white;
            }
            else
            {
                _frameImg.color = fallbackColor;
            }
        }

        private void ApplyCostRibbon(int cost, Sprite ribbonSprite, Color fallbackColor)
        {
            _ribbonGo.SetActive(cost > 0);
            if (cost <= 0) return;

            if (ribbonSprite != null)
            {
                _ribbonImg.sprite = ribbonSprite;
                _ribbonImg.color = Color.white;
            }
            else
            {
                _ribbonImg.color = fallbackColor;
            }
            _ribbonCostText.text = $"{cost}";
        }

        private static Button ConfigureNodeButton(Button btn, Action onClick)
        {
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.06f, 0.98f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.disabledColor = new Color(0.88f, 0.88f, 0.88f, 0.92f);
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private static Image CreateIconImage(Transform parent, float iconSize, Sprite sprite)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(parent, false);
            var irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = new Vector2(0f, 1f);
            irt.sizeDelta = new Vector2(iconSize, iconSize);
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            return iconImg;
        }

        private static void CreateCostRibbon(
            Transform parent,
            TMP_FontAsset font,
            out GameObject ribbonGo,
            out Image ribbonImg,
            out TextMeshProUGUI costText)
        {
            ribbonGo = new GameObject("CostRibbon", typeof(RectTransform), typeof(Image));
            ribbonGo.transform.SetParent(parent, false);
            var ribRt = ribbonGo.GetComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 0f);
            ribRt.anchorMax = new Vector2(0.5f, 0f);
            ribRt.pivot = new Vector2(0.5f, 1f);
            ribRt.anchoredPosition = new Vector2(0f, 6f);
            ribRt.sizeDelta = new Vector2(54f, 36f);
            ribbonImg = ribbonGo.GetComponent<Image>();
            ribbonImg.preserveAspect = true;
            ribbonImg.raycastTarget = false;

            costText = UiBuilderHelper.CreateText("CostText", ribbonGo.transform, "", font, 14f, Color.white, TextAlignmentOptions.Center, false);
            costText.rectTransform.offsetMin = new Vector2(2f, 7f);
            costText.rectTransform.offsetMax = new Vector2(-2f, -1f);
            ribbonGo.SetActive(false);
        }

        private static Image CreateConnectorLine(Transform linesLayer, Vector2 a, Vector2 b)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(linesLayer, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = LineLocked;

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 dir = b - a;
            rt.sizeDelta = new Vector2(dir.magnitude, 5f);
            rt.anchoredPosition = (a + b) * 0.5f;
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
