using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>Puts a readable few of the hired workers on the beach: people first, machines from the third look on.</summary>
    public class WorkerCrowdView : MonoBehaviour
    {
        private const int MaxPerWorker = 5;
        private const int MaxTotal = 34;

        private sealed class Agent
        {
            public string WorkerId;
            public WorkerJob Job;
            public Transform Tr;
            public Vector3 From;
            public Vector3 To;
            public float T;
            public float Speed;
            public float Phase;
            public float Bob;
        }

        private GameDesignDatabase _db;
        private GameState _state;
        private BeachGrid _grid;
        private Material _mat;
        private Transform _root;
        private readonly List<Agent> _agents = new List<Agent>(MaxTotal);

        public void Initialize(GameDesignDatabase db, GameState state, BeachGrid grid, Material mat, Transform root)
        {
            _db = db;
            _state = state;
            _grid = grid;
            _mat = mat;
            _root = root;
            Sync();
        }

        /// <summary>Newest workers get the places first, so a new kind is always visible.</summary>
        public void Sync()
        {
            int budget = MaxTotal;
            for (int i = _db.Workers.Count - 1; i >= 0; i--)
            {
                var w = _db.Workers[i];
                bool retired = w.Tier < _grid.ActiveTier - 1;
                int want = retired ? 0 : Mathf.Min(MaxPerWorker, _state.GetWorkerCount(w.Id), budget);
                budget -= want;
                int have = 0;
                for (int a = _agents.Count - 1; a >= 0; a--)
                {
                    if (_agents[a].WorkerId != w.Id) continue;
                    if (have++ < want) continue;
                    Destroy(_agents[a].Tr.gameObject);
                    _agents.RemoveAt(a);
                }
                for (; have < want; have++) Spawn(w);
            }
        }

        private void Spawn(WorkerData w)
        {
            var go = Build(w);
            go.name = "Worker_" + w.Id;
            go.transform.SetParent(_root, false);
            var a = new Agent
            {
                WorkerId = w.Id,
                Job = w.Job,
                Tr = go.transform,
                T = Random.value,
                Speed = Random.Range(0.28f, 0.46f),
                Phase = Random.value * 6f,
                Bob = w.Tier < 2 ? 0.14f : 0.03f
            };
            a.From = PickSpot(w.Job);
            a.To = PickSpot(w.Job);
            _agents.Add(a);
        }

        private GameObject Build(WorkerData w)
        {
            if (w.Tier < 2) return ProceduralMeshFactory.BuildCharacter(w.ShirtHex, false, _mat);
            return w.Tier < 4
                ? ProceduralMeshFactory.BuildMachine(w.ShirtHex, w.Job, w.Tier == 3 ? 1.5f : 1.1f, _mat)
                : ProceduralMeshFactory.BuildRobot(w.ShirtHex, w.Job, 1.9f, _mat);
        }

        /// <summary>Builders keep to the wall, water carriers to the lane behind it, diggers to the open sand.</summary>
        private Vector3 PickSpot(WorkerJob job)
        {
            float half = _grid.WallWidth * 0.5f;
            float x = Random.Range(-half, half);
            float behind = _grid.WallZ + 0.9f;
            float z = job == WorkerJob.Build ? behind + Random.Range(0f, 0.7f)
                : job == WorkerJob.Water ? Mathf.Lerp(behind, _grid.CastleZ, Random.Range(0.3f, 0.6f))
                : Random.Range(_grid.CastleZ - 1.2f, _grid.ActiveMaxY + 0.5f);

            // Nobody walks through the castle
            float clear = 1.3f + _grid.ActiveTier * 1.15f;
            if (Mathf.Abs(x) < clear && Mathf.Abs(z - _grid.CastleZ) < clear * 0.8f) x = (x < 0f ? -1f : 1f) * (clear + Random.Range(0f, 1.2f));
            return _grid.OnSand(_grid.CenterX + x, z);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float now = Time.time;
            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                a.T += dt * a.Speed;
                if (a.T >= 1.5f)   // works on the spot for a moment before moving on
                {
                    a.T = 0f;
                    a.From = a.To;
                    a.To = PickSpot(a.Job);
                }
                Vector3 p = Vector3.Lerp(a.From, a.To, a.T);
                p.y += Mathf.Abs(Mathf.Sin(now * 5.2f + a.Phase)) * a.Bob;
                a.Tr.position = p;
                Vector3 dir = a.To - a.From;
                if (dir.sqrMagnitude > 0.01f) a.Tr.rotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            }
        }
    }
}
