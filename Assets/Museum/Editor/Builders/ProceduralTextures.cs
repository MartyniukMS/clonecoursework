using System;
using System.IO;
using UnityEngine;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Генерація безшовних процедурних текстур (мармур, паркет, камінь, штукатурка, тканина тощо)
    /// разом із картами нормалей. Результат зберігається у PNG.
    /// </summary>
    public static class ProceduralTextures
    {
        // ------------------------------------------------------------------ periodic gradient noise
        static int[] _perm;

        static void Seed(int seed)
        {
            var rnd = new System.Random(seed);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            _perm = new int[512];
            for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        /// <summary>Періодичний шум Перліна в діапазоні ~[-1,1] з періодом period.</summary>
        static float PNoise(float x, float y, int period)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            int x0 = Mod(xi, period) & 255, x1 = Mod(xi + 1, period) & 255;
            int y0 = Mod(yi, period) & 255, y1 = Mod(yi + 1, period) & 255;
            float u = Fade(xf), v = Fade(yf);
            float n00 = Grad(_perm[_perm[x0] + y0], xf, yf);
            float n10 = Grad(_perm[_perm[x1] + y0], xf - 1f, yf);
            float n01 = Grad(_perm[_perm[x0] + y1], xf, yf - 1f);
            float n11 = Grad(_perm[_perm[x1] + y1], xf - 1f, yf - 1f);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        /// <summary>Безшовний fBm. u,v у [0,1); baseFreq - ціле число періодів на текстуру.</summary>
        static float Fbm(float u, float v, int baseFreq, int octaves, float gain = 0.5f)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int f = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * PNoise(u * f, v * f, f);
                norm += amp;
                amp *= gain;
                f *= 2;
            }
            return sum / norm; // ~[-1,1]
        }

        static float Hash01(int a, int b, int seed)
        {
            unchecked
            {
                int h = a * 374761393 + b * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        // ------------------------------------------------------------------ output helpers

        public static void Save(string path, int w, int h, Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x, y);
            tex.SetPixels(px);
            tex.Apply(false);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void SaveColorAndNormal(string dir, string name, int size, Func<float, float, (Color color, float height)> sample, float normalStrength)
        {
            var colors = new Color[size * size];
            var heights = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    var s = sample(u, v);
                    colors[y * size + x] = s.color;
                    heights[y * size + x] = s.height;
                }
            }
            Save(Path.Combine(dir, name + "_Albedo.png"), size, size, (x, y) => colors[y * size + x]);
            Save(Path.Combine(dir, name + "_Normal.png"), size, size, (x, y) =>
            {
                float hl = heights[y * size + (x - 1 + size) % size];
                float hr = heights[y * size + (x + 1) % size];
                float hd = heights[((y - 1 + size) % size) * size + x];
                float hu = heights[((y + 1) % size) * size + x];
                var n = new Vector3((hl - hr) * normalStrength, (hd - hu) * normalStrength, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            });
        }

        static Color Lin(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);

        // ------------------------------------------------------------------ generators

        static float MarbleVein(float u, float v, int seedOffset, out float cloud)
        {
            float t = Fbm(u + seedOffset * 0.17f, v, 3, 5);
            cloud = Fbm(u, v + seedOffset * 0.31f, 2, 4);
            float s = Mathf.Abs(Mathf.Sin(Mathf.PI * (6f * u + 2f * v + 3.2f * t)));
            float vein = Mathf.Pow(1f - s, 10f);
            float s2 = Mathf.Abs(Mathf.Sin(Mathf.PI * (2f * u - 4f * v + 4.5f * Fbm(u, v, 4, 4))));
            vein = Mathf.Max(vein, 0.6f * Mathf.Pow(1f - s2, 18f));
            return vein;
        }

        public static void Marble(string dir)
        {
            Seed(11);
            var baseC = new Color(0.93f, 0.92f, 0.895f);
            var veinC = new Color(0.52f, 0.53f, 0.56f);
            SaveColorAndNormal(dir, "Marble", 1024, (u, v) =>
            {
                float vein = MarbleVein(u, v, 0, out float cloud);
                Color c = Lin(baseC, veinC, vein * 0.8f);
                c *= 0.97f + 0.05f * cloud;
                c.a = 1f;
                return (c, -vein * 0.35f + cloud * 0.05f);
            }, 2.5f);
        }

        public static void FloorChecker(string dir)
        {
            Seed(23);
            var white = new Color(0.9f, 0.885f, 0.86f);
            var whiteVein = new Color(0.55f, 0.55f, 0.57f);
            var dark = new Color(0.2f, 0.2f, 0.215f);
            var darkVein = new Color(0.72f, 0.72f, 0.74f);
            const float grout = 0.006f;
            SaveColorAndNormal(dir, "FloorChecker", 1024, (u, v) =>
            {
                int tx = u < 0.5f ? 0 : 1, ty = v < 0.5f ? 0 : 1;
                bool isDark = (tx + ty) % 2 == 1;
                float lu = (u * 2f) % 1f, lv = (v * 2f) % 1f;
                float edge = Mathf.Min(Mathf.Min(lu, 1f - lu), Mathf.Min(lv, 1f - lv));
                float vein = MarbleVein(u, v, tx * 2 + ty, out float cloud);
                Color c = isDark ? Lin(dark, darkVein, vein * 0.55f) : Lin(white, whiteVein, vein * 0.7f);
                c *= 0.97f + 0.05f * cloud;
                float h = -vein * 0.15f;
                if (edge < grout)
                {
                    c = new Color(0.32f, 0.3f, 0.28f);
                    h = -1f;
                }
                else if (edge < grout * 2.2f)
                {
                    h -= (grout * 2.2f - edge) / grout * 0.5f;
                }
                c.a = 1f;
                return (c, h);
            }, 3.5f);
        }

        public static void Parquet(string dir)
        {
            Seed(37);
            const int rows = 8;
            var oak = new Color(0.55f, 0.36f, 0.2f);
            SaveColorAndNormal(dir, "Parquet", 1024, (u, v) =>
            {
                int row = Mathf.FloorToInt(v * rows);
                float lv = v * rows - row;
                float offset = (row % 2) * 0.5f + Hash01(row, 3, 1) * 0.25f;
                float pu = (u * 2f + offset) % 2f; // 2 дошки в ряду
                int plank = Mathf.FloorToInt(pu);
                float lu = pu - plank;
                float rv = Hash01(row, plank, 7);
                float grain = Fbm(u * 1f, v * 8f, 2, 4);
                float rings = Mathf.Sin((lv * 9f + grain * 3f + rv * 10f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                Color c = oak * (0.78f + 0.35f * rv);
                c = Lin(c, c * 0.72f, rings * 0.35f);
                c *= 0.95f + 0.1f * Fbm(u, v, 16, 2);
                float gap = Mathf.Min(Mathf.Min(lv, 1f - lv) * rows * 0.5f, Mathf.Min(lu, 1f - lu) * 2f);
                float h = rings * 0.05f;
                if (gap < 0.004f)
                {
                    c *= 0.35f;
                    h = -1f;
                }
                c.a = 1f;
                return (c, h);
            }, 3f);
        }

        /// <summary>Кам'яна кладка/плити. rows - рядів на текстуру, cols - блоків у ряду.</summary>
        public static void Stone(string dir, string name, int rows, int cols, Color tint, float mortar, bool stagger, int seed)
        {
            Seed(seed);
            var mortarC = tint * 0.55f;
            mortarC.a = 1f;
            SaveColorAndNormal(dir, name, 1024, (u, v) =>
            {
                int row = Mathf.FloorToInt(v * rows);
                float lv = v * rows - row;
                float off = stagger ? (row % 2) * 0.5f : 0f;
                float pu = ((u * cols + off) % cols + cols) % cols;
                int col = Mathf.FloorToInt(pu);
                float lu = pu - col;
                float rv = Hash01(row, col, seed);
                float n = Fbm(u, v, 6, 5);
                float nCoarse = Fbm(u, v, 3, 3);
                // відстань до краю блока в UV-одиницях (з урахуванням пропорцій блока)
                float ex = Mathf.Min(lu, 1f - lu) / cols;
                float ey = Mathf.Min(lv, 1f - lv) / rows;
                float edge = Mathf.Min(ex, ey) + n * 0.0025f;
                Color c = tint * (0.82f + 0.3f * rv) * (0.92f + 0.12f * n);
                float h = 0.4f + n * 0.25f + nCoarse * 0.1f;
                float m = mortar;
                if (edge < m)
                {
                    float k = Mathf.Clamp01(edge / m);
                    c = Lin(mortarC, c, k * k);
                    h = Mathf.Lerp(-0.6f, h, k);
                }
                c.a = 1f;
                return (c, h);
            }, 4f);
        }

        public static void Plaster(string dir)
        {
            Seed(51);
            SaveColorAndNormal(dir, "Plaster", 512, (u, v) =>
            {
                float n = Fbm(u, v, 8, 5);
                float n2 = Fbm(u, v, 2, 3);
                float g = 0.93f + 0.05f * n + 0.03f * n2;
                return (new Color(g, g, g, 1f), n * 0.5f);
            }, 1.2f);
        }

        public static void Fabric(string dir)
        {
            Seed(63);
            SaveColorAndNormal(dir, "Fabric", 512, (u, v) =>
            {
                float wu = Mathf.Sin(u * Mathf.PI * 2f * 128f);
                float wv = Mathf.Sin(v * Mathf.PI * 2f * 128f);
                float weave = (wu * 0.5f + 0.5f) * (wv * 0.5f + 0.5f);
                float n = Fbm(u, v, 8, 4);
                float g = 0.82f + 0.12f * weave + 0.06f * n;
                return (new Color(g, g, g, 1f), weave * 0.4f + n * 0.1f);
            }, 2f);
        }

        /// <summary>Геральдичний прапор (полотнище з бахромою).</summary>
        public static void Banner(string path, Color field, Color charge, int pattern, int seed)
        {
            Seed(seed);
            const int w = 512, h = 1024;
            Save(path, w, h, (x, y) =>
            {
                float u = x / (float)w, v = y / (float)h;
                // нижній край "ластівчин хвіст"
                float tail = 0.12f * (1f - Mathf.Abs(u - 0.5f) * 2f);
                if (v < tail) return new Color(0, 0, 0, 0);
                float n = Fbm(u, v, 8, 3);
                Color c = field;
                bool border = u < 0.05f || u > 0.95f || v > 0.96f || v < tail + 0.035f;
                float cu = u - 0.5f, cv = v - 0.55f;
                bool ch = false;
                switch (pattern)
                {
                    case 0: // хрест
                        ch = Mathf.Abs(cu) < 0.07f && Mathf.Abs(cv) < 0.3f || Mathf.Abs(cv - 0.08f) < 0.05f && Mathf.Abs(cu) < 0.28f;
                        break;
                    case 1: // шеврон
                        ch = Mathf.Abs(cv + Mathf.Abs(cu) * 1.1f - 0.05f) < 0.06f && Mathf.Abs(cu) < 0.42f;
                        break;
                    default: // ромб + смуги
                        ch = Mathf.Abs(cu) + Mathf.Abs(cv) * 0.6f < 0.2f || Mathf.Abs(cv + 0.32f) < 0.025f || Mathf.Abs(cv - 0.3f) < 0.025f;
                        break;
                }
                if (ch || border) c = charge;
                float weave = 0.94f + 0.06f * Mathf.Sin(x * 1.7f) * Mathf.Sin(y * 1.7f);
                c *= weave * (0.95f + 0.08f * n);
                c.a = 1f;
                return c;
            });
        }

        public static void Halo(string path)
        {
            const int s = 256;
            Save(path, s, s, (x, y) =>
            {
                float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.045f, 2f));
                float inner = Mathf.Clamp01(1f - r) * 0.12f;
                float a = Mathf.Clamp01(ring + inner);
                if (r > 1f) a = 0f;
                return new Color(1f, 1f, 1f, a);
            });
        }

        public static void Glow(string path)
        {
            const int s = 128;
            Save(path, s, s, (x, y) =>
            {
                float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Clamp01(1f - r);
                return new Color(1f, 1f, 1f, a * a);
            });
        }

        public static void RoundedRect(string path, int size, float radius)
        {
            Save(path, size, size, (x, y) =>
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                return new Color(1f, 1f, 1f, a);
            });
        }

        public static void Circle(string path, int size)
        {
            float r = size * 0.5f;
            Save(path, size, size, (x, y) =>
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(r - d - 0.5f));
            });
        }
    }
}
