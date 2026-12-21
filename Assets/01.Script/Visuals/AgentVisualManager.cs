using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class AgentVisualManager : MonoBehaviour
    {
        private class AgentInstance
        {
            public Transform Tr;
            public Vector3 StartPos;
            public Vector3 TargetPos;
            public float Phase;
            public float MoveT;
            public float Speed;
            public bool IsHelper;
            public string HelperId;
        }

        private GameDesignDatabase _db;
        private BeachGrid _grid;
        private HelperSystem _helpers;
        private AppealSystem _appeal;
        private Material _sandMat;
        private Transform _root;

        private readonly List<AgentInstance> _helperAgents = new List<AgentInstance>(32);
        private readonly List<AgentInstance> _spectatorAgents = new List<AgentInstance>(64);
        private static readonly string[] SpectatorColors = { "#E8483B", "#3BA4D8", "#F6C744", "#7BC96F", "#E68AC3", "#FFFFFF" };

        public void Initialize(GameDesignDatabase db, BeachGrid grid, HelperSystem helpers, AppealSystem appeal, Material sandMat, Transform root)
        {
            _db = db;
            _grid = grid;
            _helpers = helpers;
            _appeal = appeal;
            _sandMat = sandMat;
            _root = root;

            if (_helpers != null) _helpers.OnHelpersChanged += SyncAgents;
            SyncAgents();
        }

        private void OnDestroy()
        {
            if (_helpers != null) _helpers.OnHelpersChanged -= SyncAgents;
        }

        public void ClearAll()
        {
            foreach (var a in _helperAgents) if (a.Tr != null) Destroy(a.Tr.gameObject);
            foreach (var a in _spectatorAgents) if (a.Tr != null) Destroy(a.Tr.gameObject);
            _helperAgents.Clear();
            _spectatorAgents.Clear();
        }

        public void SyncAgents()
        {
            if (_db == null || _grid == null || _root == null) return;

            // Sync helpers (capped at 30)
            foreach (var a in _helperAgents) if (a.Tr != null) Destroy(a.Tr.gameObject);
            _helperAgents.Clear();

            int budget = _db.Balance.MaxHelpersVisual;
            for (int i = 0; i < _db.Helpers.Count && budget > 0; i++)
            {
                var hDef = _db.Helpers[i];
                int count = _helpers.GetCount(hDef.Id);
                int spawn = Mathf.Min(count, Mathf.Min(budget, 8));
                for (int k = 0; k < spawn; k++)
                {
                    bool parasol = hDef.Id == "grandma" && k == 0;
                    var obj = ProceduralMeshFactory.BuildCharacter(hDef.ShirtHex, parasol, _sandMat);
                    obj.name = $"Helper_{hDef.Id}_{k}";
                    obj.transform.SetParent(_root, false);
                    Vector3 p = PickActivePos(hDef.Id == "grandma");
                    obj.transform.position = p;
                    _helperAgents.Add(new AgentInstance
                    {
                        Tr = obj.transform,
                        StartPos = p,
                        TargetPos = PickActivePos(hDef.Id == "grandma"),
                        Phase = Random.value * Mathf.PI * 2f,
                        MoveT = Random.value,
                        Speed = hDef.Id == "grandma" ? 0f : Random.Range(0.28f, 0.48f),
                        IsHelper = true,
                        HelperId = hDef.Id
                    });
                    budget--;
                }
            }

            SyncSpectators();
        }

        private void SyncSpectators()
        {
            if (_appeal == null) return;
            int target = Mathf.Clamp(_appeal.SpectatorCount, 0, _db.Balance.MaxSpectatorsVisual);

            while (_spectatorAgents.Count > target)
            {
                int last = _spectatorAgents.Count - 1;
                if (_spectatorAgents[last].Tr != null) Destroy(_spectatorAgents[last].Tr.gameObject);
                _spectatorAgents.RemoveAt(last);
            }

            while (_spectatorAgents.Count < target)
            {
                string col = SpectatorColors[_spectatorAgents.Count % SpectatorColors.Length];
                var obj = ProceduralMeshFactory.BuildCharacter(col, false, _sandMat);
                obj.name = $"Spectator_{_spectatorAgents.Count}";
                obj.transform.SetParent(_root, false);
                Vector3 p = PickActivePos(true);
                obj.transform.position = p;
                _spectatorAgents.Add(new AgentInstance
                {
                    Tr = obj.transform,
                    StartPos = p,
                    TargetPos = PickActivePos(true),
                    Phase = Random.value * Mathf.PI * 2f,
                    MoveT = Random.value,
                    Speed = Random.Range(0.18f, 0.34f),
                    IsHelper = false
                });
            }
        }

        private Vector3 PickActivePos(bool backRow)
        {
            int x = Random.Range(_grid.ActiveMinX, _grid.ActiveMaxX + 1);
            int y = backRow
                ? Random.Range(Mathf.Max(_grid.ActiveMinY + 2, _grid.ActiveMaxY - 3), _grid.ActiveMaxY + 1)
                : Random.Range(_grid.ActiveMinY, _grid.ActiveMaxY + 1);
            x = Mathf.Clamp(x, 0, _grid.Width - 1);
            y = Mathf.Clamp(y, 0, _grid.Height - 1);
            return new Vector3(x + Random.Range(0.2f, 0.8f), _grid.Cells[_grid.Index(x, y)].BaseGroundCm * _grid.CmToWorldY, y + Random.Range(0.2f, 0.8f));
        }

        private float _spectatorPollTimer;

        private void Update()
        {
            if (_grid == null) return;
            _spectatorPollTimer -= Time.deltaTime;
            if (_spectatorPollTimer <= 0f)
            {
                _spectatorPollTimer = 1.0f;
                SyncSpectators();
            }

            AnimateList(_helperAgents, Time.deltaTime, Time.time);
            AnimateList(_spectatorAgents, Time.deltaTime, Time.time);
        }

        private void AnimateList(List<AgentInstance> list, float dt, float now)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a.Tr == null) continue;
                float bob = Mathf.Abs(Mathf.Sin(now * 5.2f + a.Phase)) * (a.Speed > 0.01f ? 0.14f : 0.03f);
                if (a.Speed > 0.01f)
                {
                    a.MoveT += dt * a.Speed;
                    if (a.MoveT >= 1f)
                    {
                        a.MoveT = 0f;
                        a.StartPos = a.TargetPos;
                        a.TargetPos = PickActivePos(!a.IsHelper);
                    }
                    Vector3 pos = Vector3.Lerp(a.StartPos, a.TargetPos, a.MoveT);
                    pos.y += bob;
                    a.Tr.position = pos;
                }
                else
                {
                    a.Tr.position = new Vector3(a.StartPos.x, a.StartPos.y + bob, a.StartPos.z);
                }
            }
        }
    }
}
