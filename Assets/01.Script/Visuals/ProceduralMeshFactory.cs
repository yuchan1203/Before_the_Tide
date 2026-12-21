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

        public static GameObject BuildStructureVisual(string structureId, int level, bool hasFlag, bool isCore, bool nightGlow, Material sandMat)
        {
            var root = new GameObject($"Struct_{structureId}_Lv{level}");

            switch (structureId)
            {
                case "mound":
                {
                    var baseObj = CreatePart("MoundBase", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.84f, 0.14f, 0.84f), DrySand, sandMat);
                    CreatePart("MoundTop", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.66f, 0.28f, 0.66f), Color.Lerp(DrySand, WetSand, 0.35f), sandMat);
                    if (isCore)
                    {
                        CreatePart("CorePole", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.56f, 0f), new Vector3(0.045f, 0.22f, 0.045f), WoodBrown, sandMat);
                        CreatePart("CoreFlag", PrimitiveType.Cube, root.transform, new Vector3(0.14f, 0.68f, 0f), new Vector3(0.26f, 0.16f, 0.04f), BucketRed, sandMat);
                    }
                    _ = baseObj;
                    break;
                }
                case "tower":
                {
                    float floorH = 0.42f;
                    int floors = Mathf.Max(1, level);
                    for (int f = 0; f < floors; f++)
                    {
                        float t = floors > 1 ? (float)f / (floors - 1) : 0f;
                        float radius = Mathf.Lerp(0.76f, 0.56f, t * 0.65f);
                        float yCenter = f * floorH + floorH * 0.5f;
                        Color col = Color.Lerp(WetSand, DrySand, 0.25f + 0.12f * (f % 2));
                        CreatePart($"Floor{f}", PrimitiveType.Cylinder, root.transform, new Vector3(0f, yCenter, 0f), new Vector3(radius, floorH * 0.5f, radius), col, sandMat);
                        // Subtle bucket rim ring
                        CreatePart($"Rim{f}", PrimitiveType.Cylinder, root.transform, new Vector3(0f, (f + 1) * floorH - 0.03f, 0f), new Vector3(radius + 0.06f, 0.04f, radius + 0.06f), ShadowSand, sandMat);
                    }
                    // Battlements on top
                    float topY = floors * floorH;
                    float topR = (floors > 1 ? Mathf.Lerp(0.76f, 0.56f, 0.65f) : 0.76f) * 0.42f;
                    for (int b = 0; b < 4; b++)
                    {
                        float ang = b * 90f * Mathf.Deg2Rad;
                        Vector3 p = new Vector3(Mathf.Cos(ang) * topR, topY + 0.09f, Mathf.Sin(ang) * topR);
                        CreatePart($"Merlon{b}", PrimitiveType.Cube, root.transform, p, new Vector3(0.16f, 0.16f, 0.16f), DrySand, sandMat);
                    }
                    if (hasFlag || isCore)
                    {
                        Color flagCol = isCore ? BucketRed : ShovelYellow;
                        CreatePart("FlagPole", PrimitiveType.Cylinder, root.transform, new Vector3(0f, topY + 0.36f, 0f), new Vector3(0.045f, 0.32f, 0.045f), WoodBrown, sandMat);
                        CreatePart("FlagBanner", PrimitiveType.Cube, root.transform, new Vector3(0.18f, topY + 0.54f, 0f), new Vector3(0.32f, 0.19f, 0.04f), flagCol, sandMat);
                    }
                    break;
                }
                case "wall":
                {
                    CreatePart("WallBody", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.98f, 0.56f, 0.52f), WetSand, sandMat);
                    for (int i = -1; i <= 1; i++)
                    {
                        CreatePart($"Crenel{i}", PrimitiveType.Cube, root.transform, new Vector3(i * 0.30f, 0.63f, 0f), new Vector3(0.19f, 0.16f, 0.54f), DrySand, sandMat);
                    }
                    break;
                }
                case "sandbag":
                {
                    Color bagCol = Hex("#D8C9A3");
                    for (int row = 0; row < 2; row++)
                    {
                        for (int col = 0; col < 2; col++)
                        {
                            float ox = (col - 0.5f) * 0.38f + (row % 2) * 0.08f;
                            CreatePart($"Bag_{row}_{col}", PrimitiveType.Sphere, root.transform, new Vector3(ox, 0.12f + row * 0.17f, 0f), new Vector3(0.42f, 0.22f, 0.42f), bagCol, sandMat);
                        }
                    }
                    break;
                }
                case "seawall":
                {
                    int tiers = Mathf.Max(1, level);
                    float tierH = 0.48f;
                    for (int i = 0; i < tiers; i++)
                    {
                        float d = Mathf.Lerp(0.92f, 0.66f, (float)i / Mathf.Max(1, tiers));
                        Color col = Color.Lerp(ShadowSand, WetSand, 0.4f + 0.15f * (i % 2));
                        CreatePart($"Tier{i}", PrimitiveType.Cube, root.transform, new Vector3(0f, i * tierH + tierH * 0.5f, 0f), new Vector3(0.99f, tierH, d), col, sandMat);
                    }
                    break;
                }
                case "house":
                {
                    CreatePart("HouseBody", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.26f, 0f), new Vector3(0.76f, 0.52f, 0.72f), WetSand, sandMat);
                    CreatePart("RoofL", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.60f, -0.18f), new Vector3(0.84f, 0.12f, 0.50f), BucketRed, sandMat, new Vector3(32f, 0f, 0f));
                    CreatePart("RoofR", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.60f, 0.18f), new Vector3(0.84f, 0.12f, 0.50f), BucketRed, sandMat, new Vector3(-32f, 0f, 0f));
                    Color winCol = nightGlow ? WindowGlow : Hex("#4E6070");
                    CreatePart("Window", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.30f, -0.37f), new Vector3(0.22f, 0.20f, 0.04f), winCol, sandMat);
                    CreatePart("Door", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.16f, -0.365f), new Vector3(0.18f, 0.28f, 0.04f), WoodBrown, sandMat);
                    break;
                }
                case "drain":
                {
                    CreatePart("FrameN", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.06f, 0.42f), new Vector3(0.92f, 0.10f, 0.12f), WoodBrown, sandMat);
                    CreatePart("FrameS", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.06f, -0.42f), new Vector3(0.92f, 0.10f, 0.12f), WoodBrown, sandMat);
                    for (int i = -1; i <= 1; i++)
                        CreatePart($"Bar{i}", PrimitiveType.Cube, root.transform, new Vector3(i * 0.25f, 0.08f, 0f), new Vector3(0.08f, 0.08f, 0.88f), Hex("#6E7B85"), sandMat);
                    break;
                }
                case "shell_decor":
                {
                    CreatePart("Shell1", PrimitiveType.Sphere, root.transform, new Vector3(-0.18f, 0.09f, -0.08f), new Vector3(0.26f, 0.14f, 0.26f), ShovelYellow, sandMat);
                    CreatePart("Shell2", PrimitiveType.Sphere, root.transform, new Vector3(0.18f, 0.10f, 0.08f), new Vector3(0.24f, 0.14f, 0.24f), Hex("#F4A07A"), sandMat);
                    CreatePart("Shell3", PrimitiveType.Sphere, root.transform, new Vector3(0.02f, 0.08f, 0.22f), new Vector3(0.20f, 0.12f, 0.20f), WhiteCream, sandMat);
                    break;
                }
                case "lighthouse":
                {
                    CreatePart("LhBase", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.92f, 0.22f, 0.92f), ShadowSand, sandMat);
                    for (int i = 0; i < 4; i++)
                    {
                        float r = Mathf.Lerp(0.70f, 0.42f, i / 3f);
                        Color col = (i % 2 == 0) ? WhiteCream : BucketRed;
                        CreatePart($"LhBand{i}", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.44f + i * 0.56f + 0.28f, 0f), new Vector3(r, 0.28f, r), col, sandMat);
                    }
                    float lampY = 0.44f + 4 * 0.56f;
                    CreatePart("LhDeck", PrimitiveType.Cylinder, root.transform, new Vector3(0f, lampY + 0.06f, 0f), new Vector3(0.56f, 0.06f, 0.56f), Hex("#2D3A47"), sandMat);
                    CreatePart("LhLamp", PrimitiveType.Sphere, root.transform, new Vector3(0f, lampY + 0.30f, 0f), new Vector3(0.38f, 0.36f, 0.38f), WindowGlow, sandMat);
                    CreatePart("LhRoof", PrimitiveType.Cylinder, root.transform, new Vector3(0f, lampY + 0.58f, 0f), new Vector3(0.46f, 0.12f, 0.46f), BucketRed, sandMat);
                    break;
                }
            }
            return root;
        }

        public static GameObject BuildBeachProps(Material sandMat)
        {
            var root = new GameObject("BeachStarterProps");
            // Red toy bucket
            var bucket = new GameObject("RedBucket");
            bucket.transform.SetParent(root.transform, false);
            bucket.transform.localPosition = new Vector3(-0.78f, 0f, -0.35f);
            CreatePart("Body", PrimitiveType.Cylinder, bucket.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.30f, 0.16f, 0.30f), BucketRed, sandMat);
            CreatePart("Rim", PrimitiveType.Cylinder, bucket.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.34f, 0.03f, 0.34f), Color.Lerp(BucketRed, Color.white, 0.2f), sandMat);

            // Yellow toy shovel
            var shovel = new GameObject("YellowShovel");
            shovel.transform.SetParent(root.transform, false);
            shovel.transform.localPosition = new Vector3(0.80f, 0.05f, -0.22f);
            shovel.transform.localRotation = Quaternion.Euler(22f, 28f, -18f);
            CreatePart("Handle", PrimitiveType.Cylinder, shovel.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.05f, 0.28f, 0.05f), ShovelYellow, sandMat);
            CreatePart("Blade", PrimitiveType.Cube, shovel.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.18f, 0.18f, 0.04f), ShovelYellow, sandMat);
            CreatePart("Grip", PrimitiveType.Cube, shovel.transform, new Vector3(0f, 0.54f, 0f), new Vector3(0.16f, 0.05f, 0.05f), ShovelYellow, sandMat);
            return root;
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

        public static GameObject BuildShellPickup(Material sandMat)
        {
            var root = new GameObject("ShellPickup");
            CreatePart("Shell", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.32f, 0.16f, 0.28f), ShovelYellow, sandMat);
            CreatePart("Highlight", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.14f, 0.10f, 0.14f), WhiteCream, sandMat);
            return root;
        }
    }
}
