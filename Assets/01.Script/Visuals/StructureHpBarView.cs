using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>
    /// Creates and updates a world-space billboarded HP bar with a trailing damage ghost bar.
    /// </summary>
    public class StructureHpBarView
    {
        private static readonly Color BgColor = new Color(0.10f, 0.14f, 0.20f);
        private static readonly Color GhostColor = new Color(0.98f, 0.98f, 0.96f);
        private static readonly Color HighHpColor = new Color(0.28f, 0.84f, 0.42f);
        private static readonly Color MidHpColor = new Color(0.96f, 0.72f, 0.22f);
        private static readonly Color LowHpColor = new Color(0.92f, 0.28f, 0.24f);
        private static readonly Color InitialFillColor = new Color(0.32f, 0.85f, 0.42f);

        private readonly GameObject _root;
        private readonly Transform _fill;
        private readonly Transform _ghost;
        private readonly MeshRenderer _fillRenderer;
        private readonly MaterialPropertyBlock _mpb;
        private readonly bool _isCoreCastle;
        private readonly float _innerWidth;
        private readonly float _innerHeight;
        private float _ghostRatio;

        private StructureHpBarView(
            GameObject root,
            Transform fill,
            Transform ghost,
            MeshRenderer fillRenderer,
            MaterialPropertyBlock mpb,
            bool isCoreCastle,
            float innerWidth,
            float innerHeight,
            float initialRatio)
        {
            _root = root;
            _fill = fill;
            _ghost = ghost;
            _fillRenderer = fillRenderer;
            _mpb = mpb;
            _isCoreCastle = isCoreCastle;
            _innerWidth = innerWidth;
            _innerHeight = innerHeight;
            _ghostRatio = initialRatio;
        }

        public static StructureHpBarView Create(
            Transform parent,
            ref Cell cell,
            float cmToWorldY,
            Material sandMat,
            MaterialPropertyBlock mpb)
        {
            if (!cell.IsStandingStructure) return null;

            bool isCore = cell.IsCoreCastle;
            float w = isCore ? 1.24f : 0.76f;
            float hBar = isCore ? 0.14f : 0.08f;
            float innerW = w - 0.08f;
            float innerH = hBar - 0.04f;

            var bar = new GameObject("HpBar");
            bar.transform.SetParent(parent, false);
            float y = Mathf.Max(
                isCore ? 1.78f : 0.75f,
                cell.StructureHeightCm * cmToWorldY + (isCore ? 1.30f : 0.65f));
            bar.transform.localPosition = new Vector3(0f, y, 0f);

            ProceduralMeshFactory.CreatePart("Bg", PrimitiveType.Cube, bar.transform, Vector3.zero, new Vector3(w, hBar, 0.04f), BgColor, sandMat);
            var ghost = ProceduralMeshFactory.CreatePart("Ghost", PrimitiveType.Cube, bar.transform, new Vector3(0f, 0f, -0.02f), new Vector3(innerW, innerH, 0.025f), GhostColor, sandMat);
            var fill = ProceduralMeshFactory.CreatePart("Fill", PrimitiveType.Cube, bar.transform, new Vector3(0f, 0f, -0.032f), new Vector3(innerW, innerH, 0.025f), InitialFillColor, sandMat);
            bar.SetActive(isCore);

            float initialRatio = cell.MaxHp > 0f ? Mathf.Clamp01(cell.Hp / cell.MaxHp) : 1f;
            float updateH = isCore ? 0.10f : 0.045f;
            return new StructureHpBarView(
                bar,
                fill.transform,
                ghost.transform,
                fill.GetComponent<MeshRenderer>(),
                mpb,
                isCore,
                innerW,
                updateH,
                initialRatio);
        }

        public void FaceCamera(Camera cam)
        {
            if (_root != null && _root.activeSelf && cam != null)
                _root.transform.rotation = cam.transform.rotation;
        }

        public void UpdateBar(ref Cell cell, float dt)
        {
            if (_root == null || _fill == null) return;
            bool show = cell.IsStandingStructure && cell.MaxHp > 0f && (_isCoreCastle || cell.Hp < cell.MaxHp * 0.99f);
            _root.SetActive(show);
            if (!show) return;

            float ratio = Mathf.Clamp01(cell.Hp / cell.MaxHp);
            _ghostRatio = Mathf.MoveTowards(_ghostRatio, ratio, dt * 0.55f);

            _fill.localScale = new Vector3(_innerWidth * ratio, _innerHeight, 0.025f);
            _fill.localPosition = new Vector3(-_innerWidth * 0.5f * (1f - ratio), 0f, -0.032f);

            if (_ghost != null)
            {
                _ghost.localScale = new Vector3(_innerWidth * _ghostRatio, _innerHeight, 0.025f);
                _ghost.localPosition = new Vector3(-_innerWidth * 0.5f * (1f - _ghostRatio), 0f, -0.02f);
            }

            if (_fillRenderer != null)
            {
                Color col = ratio > 0.55f ? HighHpColor
                          : ratio > 0.28f ? MidHpColor
                          : LowHpColor;
                _fillRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", col);
                _fillRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
