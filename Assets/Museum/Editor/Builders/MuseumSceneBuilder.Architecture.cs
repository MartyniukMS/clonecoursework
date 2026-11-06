using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Архітектура музею. План (вигляд зверху, X - праворуч, Z - вперед):
    ///   Лобі            x ∈ [-11, 11], z ∈ [-8, -1]
    ///   Зала мистецтва  x ∈ [-11, 0],  z ∈ [-1, 10]
    ///   Лицарська зала  x ∈ [0, 11],   z ∈ [-1, 10]
    /// Між лобі та залами - стіна з двома прорізами 6 м, між залами - перегородка x = 0.
    /// </summary>
    public static partial class MuseumSceneBuilder
    {
        const float XMin = -11f, XMax = 11f, ZMin = -8f, ZMax = 10f, ZFront = -1f;
        const float OpeningHeight = 3.6f;

        static void BuildArchitecture(Transform env)
        {
            var floors = Go("Floors", env, Vector3.zero).transform;
            FloorArea(floors, "Lobby", XMin, XMax, ZMin, ZFront, M["Floor_Parquet"]);
            FloorArea(floors, "ArtHall", XMin, 0f, ZFront, ZMax, M["Floor_MarbleChecker"]);
            FloorArea(floors, "KnightHall", 0f, XMax, ZFront, ZMax, M["Floor_Flagstone"]);

            var walls = Go("Walls", env, Vector3.zero).transform;
            var cream = M["Wall_Cream"];
            var burgundy = M["Wall_Burgundy"];
            var stone = M["Wall_Stone"];
            float t = WallThickness;

            // зовнішні стіни (внутрішня поверхня на межі приміщення)
            WallFace(walls, "South_Lobby", new Vector2(XMin, ZMin), new Vector2(XMax, ZMin), Vector2.up, cream, 0f, WallHeight, t);
            WallFace(walls, "West_Lobby", new Vector2(XMin, ZMin), new Vector2(XMin, ZFront), Vector2.right, cream, 0f, WallHeight, t);
            WallFace(walls, "East_Lobby", new Vector2(XMax, ZMin), new Vector2(XMax, ZFront), Vector2.left, cream, 0f, WallHeight, t);
            WallFace(walls, "West_Art", new Vector2(XMin, ZFront), new Vector2(XMin, ZMax), Vector2.right, burgundy, 0f, WallHeight, t);
            WallFace(walls, "North_Art", new Vector2(XMin, ZMax), new Vector2(0f, ZMax), Vector2.down, burgundy, 0f, WallHeight, t);
            WallFace(walls, "East_Knight", new Vector2(XMax, ZFront), new Vector2(XMax, ZMax), Vector2.left, stone, 0f, WallHeight, t);
            WallFace(walls, "North_Knight", new Vector2(0f, ZMax), new Vector2(XMax, ZMax), Vector2.down, stone, 0f, WallHeight, t);

            // перегородка між залами (два шари з різними матеріалами)
            WallFace(walls, "Partition_ArtSide", new Vector2(-0.15f, ZFront + 0.15f), new Vector2(-0.15f, ZMax), Vector2.left, burgundy, 0f, WallHeight, 0.15f, true, true);
            WallFace(walls, "Partition_KnightSide", new Vector2(0.15f, ZFront + 0.15f), new Vector2(0.15f, ZMax), Vector2.right, stone, 0f, WallHeight, 0.15f, true, true);

            // передня стіна (лобі ↔ зали) з прорізами x ∈ [-8.5,-2.5] та [2.5, 8.5]
            float[,] solid = { { XMin, -8.5f }, { -2.5f, 2.5f }, { 8.5f, XMax } };
            for (int i = 0; i < 3; i++)
            {
                float a = solid[i, 0], b = solid[i, 1];
                WallFace(walls, $"Front_Lobby_{i}", new Vector2(a, ZFront - 0.15f), new Vector2(b, ZFront - 0.15f), Vector2.down, cream, 0f, WallHeight, 0.15f, true, true);
                if (a < 0f && b > 0f)
                {
                    WallFace(walls, $"Front_Art_{i}", new Vector2(a, ZFront + 0.15f), new Vector2(-0.15f, ZFront + 0.15f), Vector2.up, burgundy, 0f, WallHeight, 0.15f, true, true);
                    WallFace(walls, $"Front_Knight_{i}", new Vector2(0.15f, ZFront + 0.15f), new Vector2(b, ZFront + 0.15f), Vector2.up, stone, 0f, WallHeight, 0.15f, true, true);
                }
                else
                {
                    WallFace(walls, $"Front_Hall_{i}", new Vector2(a, ZFront + 0.15f), new Vector2(b, ZFront + 0.15f), Vector2.up, a < 0f ? burgundy : stone, 0f, WallHeight, 0.15f, true, true);
                }
            }
            // перемички над прорізами
            foreach (var (a, b, hallMat, name) in new[] { (-8.5f, -2.5f, burgundy, "Art"), (2.5f, 8.5f, stone, "Knight") })
            {
                WallFace(walls, $"Lintel_Lobby_{name}", new Vector2(a, ZFront - 0.15f), new Vector2(b, ZFront - 0.15f), Vector2.down, cream, OpeningHeight, WallHeight, 0.15f, false);
                WallFace(walls, $"Lintel_Hall_{name}", new Vector2(a, ZFront + 0.15f), new Vector2(b, ZFront + 0.15f), Vector2.up, hallMat, OpeningHeight, WallHeight, 0.15f, false);
                // обрамлення прорізу (пілястри та архітрав)
                var marble = M["Marble_White"];
                Box($"Pilaster_{name}_A", walls, new Vector3(a + 0.2f, OpeningHeight * 0.5f, ZFront), new Vector3(0.4f, OpeningHeight, 0.5f), marble);
                Box($"Pilaster_{name}_B", walls, new Vector3(b - 0.2f, OpeningHeight * 0.5f, ZFront), new Vector3(0.4f, OpeningHeight, 0.5f), marble);
                Box($"Architrave_{name}", walls, new Vector3((a + b) * 0.5f, OpeningHeight + 0.12f, ZFront), new Vector3(b - a + 0.2f, 0.24f, 0.55f), marble);
            }

            BuildCeiling(env);
        }

        static void FloorArea(Transform parent, string name, float x0, float x1, float z0, float z1, Material mat)
        {
            var root = Go("Floor_" + name, parent, Vector3.zero).transform;
            const float tile = 2.2f;
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / tile));
            int nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / tile));
            float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var c = new Vector3(x0 + w * (i + 0.5f), -0.05f, z0 + d * (j + 0.5f));
                    // колайдер підлоги - окремий об'єкт для телепортації, тут лише візуал
                    Box($"Tile_{i}_{j}", root, c, new Vector3(w, 0.1f, d), mat, false, false);
                }
        }

        /// <summary>
        /// Стіна, задана лінією внутрішньої поверхні (a→b) та нормаллю всередину приміщення.
        /// Розбивається на сегменти ≤ 3 м (обмеження Forward-рендерингу на кількість джерел світла на об'єкт).
        /// </summary>
        static void WallFace(Transform parent, string name, Vector2 a, Vector2 b, Vector2 inward, Material mat,
            float y0, float y1, float thickness, bool baseboard = true, bool thin = false)
        {
            var root = Go("Wall_" + name, parent, Vector3.zero).transform;
            Vector2 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.01f) return;
            dir /= len;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 3f));
            float seg = len / n;
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            float h = y1 - y0;
            for (int i = 0; i < n; i++)
            {
                Vector2 c = a + dir * (seg * (i + 0.5f)) - inward * (thickness * 0.5f);
                var size = alongX ? new Vector3(seg, h, thickness) : new Vector3(thickness, h, seg);
                Box($"Seg_{i}", root, new Vector3(c.x, (y0 + y1) * 0.5f, c.y), size, mat);
            }
            if (baseboard && y0 <= 0.001f)
            {
                Vector2 c = a + dir * (len * 0.5f) + inward * 0.012f;
                var size = alongX ? new Vector3(len, 0.14f, 0.024f) : new Vector3(0.024f, 0.14f, len);
                Box("Baseboard", root, new Vector3(c.x, 0.07f, c.y), size, M["Trim_DarkWood"], false);
                Vector2 c2 = a + dir * (len * 0.5f) + inward * 0.03f;
                var size2 = alongX ? new Vector3(len, 0.08f, 0.06f) : new Vector3(0.06f, 0.08f, len);
                if (y1 >= WallHeight - 0.01f)
                    Box("Cornice", root, new Vector3(c2.x, WallHeight - 0.04f, c2.y), size2, M["Ceiling_White"], false, false);
            }
        }

        static void BuildCeiling(Transform env)
        {
            var root = Go("Ceiling", env, Vector3.zero).transform;
            const float tile = 2.75f;
            int nx = Mathf.CeilToInt((XMax - XMin) / tile), nz = Mathf.CeilToInt((ZMax - ZMin) / tile);
            float w = (XMax - XMin) / nx, d = (ZMax - ZMin) / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var c = new Vector3(XMin + w * (i + 0.5f), WallHeight + 0.1f, ZMin + d * (j + 0.5f));
                    // стеля не відкидає тіні - денне світло «проходить» крізь світлові ліхтарі
                    Box($"Tile_{i}_{j}", root, c, new Vector3(w, 0.2f, d), M["Ceiling_White"], false, false);
                }

            var panels = Go("SkylightPanels", root, Vector3.zero).transform;
            var lit = M["Ceiling_LightPanel"];
            void Panel(float x, float z, float sx, float sz)
            {
                var p = Box($"Panel_{x:0.#}_{z:0.#}", panels, new Vector3(x, WallHeight - 0.015f, z), new Vector3(sx, 0.03f, sz), lit, false, false, false);
                var frame = M["Trim_DarkWood"];
                Box("FrameN", p.transform, new Vector3(0, -0.01f, sz * 0.5f + 0.04f), new Vector3(sx + 0.16f, 0.05f, 0.08f), frame, false, false, false);
                Box("FrameS", p.transform, new Vector3(0, -0.01f, -sz * 0.5f - 0.04f), new Vector3(sx + 0.16f, 0.05f, 0.08f), frame, false, false, false);
                Box("FrameE", p.transform, new Vector3(sx * 0.5f + 0.04f, -0.01f, 0), new Vector3(0.08f, 0.05f, sz), frame, false, false, false);
                Box("FrameW", p.transform, new Vector3(-sx * 0.5f - 0.04f, -0.01f, 0), new Vector3(0.08f, 0.05f, sz), frame, false, false, false);
            }
            foreach (float x in new[] { -7.8f, -3.2f })
                foreach (float z in new[] { 1.8f, 7.2f })
                    Panel(x, z, 2.4f, 2.4f);
            foreach (float x in new[] { 3.2f, 7.8f })
                foreach (float z in new[] { 1.8f, 7.2f })
                    Panel(x, z, 2.4f, 2.4f);
            Panel(-5.5f, -4.5f, 3.2f, 2.2f);
            Panel(5.5f, -4.5f, 3.2f, 2.2f);
            Panel(0f, -4.5f, 2.2f, 2.2f);
        }

        // ------------------------------------------------------------------ decor

        static void BuildDecor(Transform env)
        {
            var decor = Go("Decor", env, Vector3.zero).transform;

            // вхідні двері (декоративні) у південній стіні лобі
            var door = Go("EntranceDoor", decor, new Vector3(0f, 0f, ZMin)).transform;
            Box("Frame_L", door, new Vector3(-1.35f, 1.7f, 0.06f), new Vector3(0.18f, 3.4f, 0.12f), M["Trim_Gold"], false);
            Box("Frame_R", door, new Vector3(1.35f, 1.7f, 0.06f), new Vector3(0.18f, 3.4f, 0.12f), M["Trim_Gold"], false);
            Box("Frame_T", door, new Vector3(0f, 3.45f, 0.06f), new Vector3(2.9f, 0.2f, 0.12f), M["Trim_Gold"], false);
            for (int s = -1; s <= 1; s += 2)
            {
                Box($"Leaf_{s}", door, new Vector3(s * 0.63f, 1.65f, 0.04f), new Vector3(1.22f, 3.3f, 0.07f), M["Door_Wood"], false, true, false);
                Box($"PanelTop_{s}", door, new Vector3(s * 0.63f, 2.45f, 0.085f), new Vector3(0.85f, 1.1f, 0.025f), M["Door_Wood"], false, true, false);
                Box($"PanelBot_{s}", door, new Vector3(s * 0.63f, 0.95f, 0.085f), new Vector3(0.85f, 1.2f, 0.025f), M["Door_Wood"], false, true, false);
                Box($"Handle_{s}", door, new Vector3(s * 0.12f, 1.25f, 0.12f), new Vector3(0.04f, 0.35f, 0.04f), M["Metal_Brass"], false, true, false);
            }

            // килимова доріжка у лобі
            Box("CarpetRunner", decor, new Vector3(0f, 0.006f, -4.65f), new Vector3(2.4f, 0.012f, 6.5f), M["Fabric_Red"], false, false, false);
            Box("CarpetBorder_L", decor, new Vector3(-1.23f, 0.008f, -4.65f), new Vector3(0.06f, 0.016f, 6.5f), M["Trim_Gold"], false, false, false);
            Box("CarpetBorder_R", decor, new Vector3(1.23f, 0.008f, -4.65f), new Vector3(0.06f, 0.016f, 6.5f), M["Trim_Gold"], false, false, false);

            // лавки
            Bench(decor, "Bench_Lobby_W", new Vector3(-7.8f, 0f, -6.2f), 0f);
            Bench(decor, "Bench_Lobby_E", new Vector3(7.8f, 0f, -6.2f), 0f);
            Bench(decor, "Bench_Art", new Vector3(-7.7f, 0f, 4.5f), 90f);
            Bench(decor, "Bench_Knight", new Vector3(5.5f, 0f, 0.4f), 0f);

            // рослини в кутах лобі
            foreach (var p in new[] { new Vector3(-10.3f, 0, -7.3f), new Vector3(10.3f, 0, -7.3f), new Vector3(-10.3f, 0, -1.8f), new Vector3(10.3f, 0, -1.8f) })
                Plant(decor, p);

            // лицарська зала: прапори та смолоскипи
            var banners = Go("Banners", decor, Vector3.zero).transform;
            Banner(banners, "Banner_East_1", new Vector3(XMax - 0.05f, 3.0f, 1.6f), -90f, "Banner_Red", 1.0f, 2.0f);
            Banner(banners, "Banner_East_2", new Vector3(XMax - 0.05f, 3.0f, 5.0f), -90f, "Banner_Blue", 1.0f, 2.0f);
            Banner(banners, "Banner_East_3", new Vector3(XMax - 0.05f, 3.0f, 8.4f), -90f, "Banner_Green", 1.0f, 2.0f);
            Banner(banners, "Banner_North_Big", new Vector3(5.5f, 3.0f, ZMax - 0.05f), 180f, "Banner_Red", 1.8f, 3.2f);
            Banner(banners, "Banner_Partition", new Vector3(0.2f, 3.0f, 8.3f), 90f, "Banner_Blue", 1.0f, 2.0f);

            var torches = Go("Torches", decor, Vector3.zero).transform;
            Torch(torches, new Vector3(XMax - 0.1f, 2.5f, 3.3f), -90f);
            Torch(torches, new Vector3(XMax - 0.1f, 2.5f, 6.7f), -90f);
            Torch(torches, new Vector3(0.25f, 2.5f, 2.0f), 90f);
            Torch(torches, new Vector3(0.25f, 2.5f, 5.6f), 90f);
        }

        static void Bench(Transform parent, string name, Vector3 pos, float yaw)
        {
            var b = Go(name, parent, pos, Quaternion.Euler(0f, yaw, 0f)).transform;
            Box("Seat", b, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.07f, 0.48f), M["Trim_DarkWood"], true, true, false);
            Box("Cushion", b, new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 0.04f, 0.42f), M["Fabric_Velvet"], false, true, false);
            Box("Leg_L", b, new Vector3(-0.72f, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.42f), M["Metal_Iron"], false, true, false);
            Box("Leg_R", b, new Vector3(0.72f, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.42f), M["Metal_Iron"], false, true, false);
        }

        static void Plant(Transform parent, Vector3 pos)
        {
            var p = Go("Plant", parent, pos).transform;
            Cylinder("Pot", p, Vector3.zero, 0.3f, 0.55f, M["Pot_Ceramic"], true, 32);
            Cylinder("PotRim", p, new Vector3(0, 0.55f, 0), 0.33f, 0.05f, M["Trim_Gold"], false, 32);
            var rnd = new System.Random((int)(pos.x * 10 + pos.z * 100));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                var off = new Vector3(Mathf.Cos(a) * 0.18f, 0.95f + (float)rnd.NextDouble() * 0.45f, Mathf.Sin(a) * 0.18f);
                Sphere("Leaves", p, off, 0.42f + (float)rnd.NextDouble() * 0.18f, M["Plant_Leaf"]);
            }
            Sphere("LeavesTop", p, new Vector3(0, 1.45f, 0), 0.5f, M["Plant_Leaf"]);
        }

        static void Banner(Transform parent, string name, Vector3 pos, float yaw, string mat, float w, float h)
        {
            var b = Go(name, parent, pos, Quaternion.Euler(0f, yaw, 0f)).transform;
            var cloth = Go("Cloth", b, new Vector3(0f, 0f, 0.02f));
            cloth.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Canvas(w, h);
            var mr = cloth.AddComponent<MeshRenderer>();
            mr.sharedMaterial = M[mat];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            Box("Rod", b, new Vector3(0f, h * 0.5f + 0.04f, 0.05f), new Vector3(w + 0.2f, 0.04f, 0.04f), M["Metal_Iron"], false, true, false);
            Sphere("RodEndL", b, new Vector3(-(w * 0.5f + 0.12f), h * 0.5f + 0.04f, 0.05f), 0.07f, M["Metal_Brass"]);
            Sphere("RodEndR", b, new Vector3(w * 0.5f + 0.12f, h * 0.5f + 0.04f, 0.05f), 0.07f, M["Metal_Brass"]);
        }

        static void Torch(Transform parent, Vector3 pos, float yaw)
        {
            var t = Go("Torch", parent, pos, Quaternion.Euler(0f, yaw, 0f)).transform;
            Box("Bracket", t, new Vector3(0f, -0.15f, 0.08f), new Vector3(0.06f, 0.06f, 0.18f), M["Metal_Iron"], false, true, false);
            var cup = Cylinder("Cup", t, new Vector3(0f, -0.05f, 0.17f), 0.07f, 0.12f, M["Metal_Iron"], false, 16);
            cup.transform.localScale = new Vector3(1f, 1f, 1f);
            Sphere("Flame", t, new Vector3(0f, 0.12f, 0.17f), 0.1f, M["Torch_Flame"]);
            var glow = Go("FlameGlow", t, new Vector3(0f, 0.14f, 0.17f));
            glow.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Canvas(0.5f, 0.5f);
            var gmr = glow.AddComponent<MeshRenderer>();
            gmr.sharedMaterial = M["FX_FlameGlow"];
            gmr.shadowCastingMode = ShadowCastingMode.Off;
            glow.AddComponent<Billboard>().smoothing = 0f;
            var l = AddLight("TorchLight", t, new Vector3(0f, 0.2f, 0.3f), LightType.Point, new Color(1f, 0.62f, 0.3f), 1.4f, 4.5f);
            l.gameObject.AddComponent<LightFlicker>();
        }
    }
}
