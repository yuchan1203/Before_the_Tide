using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public static class ProceduralMeshFactory
    {
        public static readonly Color DrySand = Hex("#E9D5A8");
        public static readonly Color WetSand = Hex("#C8A26E");
        public static readonly Color ShadowSand = Hex("#B89260");
        public static readonly Color BucketRed = Hex("#E8483B");
        public static readonly Color ShovelYellow = Hex("#F6C744");
        public static readonly Color ShallowWater = Hex("#7FD6D0");
        public static readonly Color DeepWater = Hex("#2F8FA8");
        public static readonly Color WoodBrown = Hex("#8C5E3C");
        public static readonly Color WhiteCream = Hex("#FFF8E8");
        public static readonly Color WindowGlow = Hex("#FFE07D");

        // CreatePrimitive adds these itself; unless code names them, web builds strip them and log an error per part
        private static readonly System.Type[] PrimitiveColliders = { typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider) };

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
            return Color.white;
        }

        public static Mesh BuildColoredBox(Vector3 size, Vector3 center, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var src = go.GetComponent<MeshFilter>().sharedMesh;
            var mesh = Object.Instantiate(src);
            Object.DestroyImmediate(go);

            var verts = mesh.vertices;
            var colors = new Color32[verts.Length];
            Color32 c32 = color;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = Vector3.Scale(verts[i], size) + center;
                colors[i] = c32;
            }
            mesh.vertices = verts;
            mesh.colors32 = colors;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject CreatePart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color, Material mat, Vector3 localEuler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            var mf = go.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(mf.sharedMesh);
            var cols = new Color32[mesh.vertexCount];
            Color32 c32 = color;
            for (int i = 0; i < cols.Length; i++) cols[i] = c32;
            mesh.colors32 = cols;
            mf.sharedMesh = mesh;

            var mr = go.GetComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        /// <summary>Boxy vehicle. The tool in front tells the job: scoop, crane arm or water cannon.</summary>
        public static GameObject BuildMachine(string hex, Data.WorkerJob job, float scale, Material mat)
        {
            var root = new GameObject("Machine");
            Color body = Hex(hex);
            Color dark = Hex("#3B4650");
            var t = root.transform;
            CreatePart("TrackL", PrimitiveType.Cube, t, new Vector3(-0.30f, 0.12f, 0f), new Vector3(0.18f, 0.24f, 0.86f), dark, mat);
            CreatePart("TrackR", PrimitiveType.Cube, t, new Vector3(0.30f, 0.12f, 0f), new Vector3(0.18f, 0.24f, 0.86f), dark, mat);
            CreatePart("Body", PrimitiveType.Cube, t, new Vector3(0f, 0.38f, -0.08f), new Vector3(0.66f, 0.30f, 0.72f), body, mat);
            CreatePart("Cab", PrimitiveType.Cube, t, new Vector3(-0.12f, 0.66f, -0.02f), new Vector3(0.34f, 0.28f, 0.34f), WhiteCream, mat);
            AddTool(t, job, new Vector3(0.14f, 0.52f, 0.30f), body, dark, mat);
            t.localScale = Vector3.one * scale;
            return root;
        }

        public static GameObject BuildRobot(string hex, Data.WorkerJob job, float scale, Material mat)
        {
            var root = new GameObject("Robot");
            Color body = Hex(hex);
            Color dark = Hex("#3B4650");
            var t = root.transform;
            CreatePart("LegL", PrimitiveType.Cube, t, new Vector3(-0.18f, 0.22f, 0f), new Vector3(0.18f, 0.44f, 0.24f), dark, mat);
            CreatePart("LegR", PrimitiveType.Cube, t, new Vector3(0.18f, 0.22f, 0f), new Vector3(0.18f, 0.44f, 0.24f), dark, mat);
            CreatePart("Body", PrimitiveType.Cube, t, new Vector3(0f, 0.72f, 0f), new Vector3(0.66f, 0.58f, 0.44f), body, mat);
            CreatePart("Head", PrimitiveType.Cube, t, new Vector3(0f, 1.18f, 0f), new Vector3(0.38f, 0.28f, 0.34f), WhiteCream, mat);
            CreatePart("Eye", PrimitiveType.Cube, t, new Vector3(0f, 1.20f, 0.17f), new Vector3(0.28f, 0.09f, 0.04f), DeepWater, mat);
            CreatePart("ArmL", PrimitiveType.Cube, t, new Vector3(-0.42f, 0.70f, 0.06f), new Vector3(0.15f, 0.50f, 0.18f), dark, mat);
            AddTool(t, job, new Vector3(0.42f, 0.78f, 0.10f), body, dark, mat);
            t.localScale = Vector3.one * scale;
            return root;
        }

        private static void AddTool(Transform t, Data.WorkerJob job, Vector3 at, Color body, Color dark, Material mat)
        {
            switch (job)
            {
                case Data.WorkerJob.Gather:
                    CreatePart("Arm", PrimitiveType.Cube, t, at + new Vector3(0f, 0.02f, 0.20f), new Vector3(0.12f, 0.12f, 0.56f), body, mat, new Vector3(28f, 0f, 0f));
                    CreatePart("Scoop", PrimitiveType.Cube, t, at + new Vector3(0f, -0.20f, 0.48f), new Vector3(0.34f, 0.24f, 0.20f), dark, mat);
                    break;
                case Data.WorkerJob.Build:
                    CreatePart("Boom", PrimitiveType.Cube, t, at + new Vector3(0f, 0.42f, 0.18f), new Vector3(0.10f, 1.05f, 0.10f), body, mat, new Vector3(28f, 0f, 0f));
                    CreatePart("Block", PrimitiveType.Cube, t, at + new Vector3(0f, 0.55f, 0.52f), new Vector3(0.26f, 0.22f, 0.26f), WetSand, mat);
                    break;
                default:
                    CreatePart("Tank", PrimitiveType.Cylinder, t, at + new Vector3(0f, 0.20f, -0.34f), new Vector3(0.36f, 0.22f, 0.36f), ShallowWater, mat);
                    CreatePart("Nozzle", PrimitiveType.Cylinder, t, at + new Vector3(0f, 0.10f, 0.22f), new Vector3(0.11f, 0.30f, 0.11f), dark, mat, new Vector3(68f, 0f, 0f));
                    break;
            }
        }

        public static GameObject BuildCharacter(string shirtHex, bool withParasol, Material sandMat)
        {
            var root = new GameObject("Character");
            Color skin = Hex("#F7D4B6");
            Color shirt = Hex(shirtHex);
            CreatePart("Body", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.24f, 0.18f, 0.24f), shirt, sandMat);
            CreatePart("Head", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.30f, 0.30f, 0.30f), skin, sandMat);
            CreatePart("Hat", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.62f, 0f), new Vector3(0.34f, 0.03f, 0.34f), Color.Lerp(shirt, Color.white, 0.35f), sandMat);

            if (withParasol)
            {
                CreatePart("ParasolPole", PrimitiveType.Cylinder, root.transform, new Vector3(0.32f, 0.56f, 0f), new Vector3(0.04f, 0.56f, 0.04f), WoodBrown, sandMat);
                CreatePart("ParasolTop", PrimitiveType.Cylinder, root.transform, new Vector3(0.32f, 1.08f, 0f), new Vector3(1.15f, 0.06f, 1.15f), BucketRed, sandMat);
            }
            return root;
        }
    }
}
