using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Створює та зберігає всі ресурси музею: процедурні текстури, матеріали URP, звуки,
    /// динамічний шрифт з кирилицею, спрайти UI, профіль постобробки та дані експонатів.
    /// </summary>
    public static class MuseumAssets
    {
        public const string Root = "Assets/Museum";
        public const string GenTex = Root + "/Textures/Generated";
        public const string UITex = Root + "/Textures/UI";
        public const string Paintings = Root + "/Textures/Paintings";
        public const string Mats = Root + "/Materials";
        public const string AudioDir = Root + "/Audio";
        public const string FontPath = Root + "/Fonts/Inter-Regular Dynamic SDF.asset";
        public const string DataDir = Root + "/Data/Exhibits";
        public const string SettingsDir = Root + "/Settings";
        public const string Models = Root + "/Models";

        public static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();
        public static readonly Dictionary<string, AudioClip> Audio = new Dictionary<string, AudioClip>();
        public static readonly Dictionary<string, ExhibitData> Data = new Dictionary<string, ExhibitData>();
        public static readonly Dictionary<string, Texture2D> PaintingTex = new Dictionary<string, Texture2D>();
        public static TMP_FontAsset Font;
        public static Sprite Rounded, Circle;
        public static VolumeProfile Volume;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        public static void CreateAll(bool forceTextures = false)
        {
            foreach (var d in new[] { GenTex, UITex, Mats, AudioDir, Root + "/Fonts", DataDir, SettingsDir, Root + "/Meshes", Root + "/Prefabs", Root + "/Scenes" })
                Directory.CreateDirectory(d);

            GenerateTextures(forceTextures);
            GenerateAudio(forceTextures);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Rounded = AssetDatabase.LoadAssetAtPath<Sprite>(UITex + "/RoundedRect.png");
            Circle = AssetDatabase.LoadAssetAtPath<Sprite>(UITex + "/Circle.png");
            CreateFont();
            UIFactory.Font = Font;
            UIFactory.Rounded = Rounded;
            UIFactory.Circle = Circle;

            LoadAudio();
            CreateMaterials();
            CreateVolumeProfile();
            CreateExhibitData();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ textures & audio

        static void GenerateTextures(bool force)
        {
            void Gen(string file, System.Action action)
            {
                if (force || !File.Exists(file)) action();
            }

            Gen(GenTex + "/Marble_Albedo.png", () => ProceduralTextures.Marble(GenTex));
            Gen(GenTex + "/FloorChecker_Albedo.png", () => ProceduralTextures.FloorChecker(GenTex));
            Gen(GenTex + "/Parquet_Albedo.png", () => ProceduralTextures.Parquet(GenTex));
            Gen(GenTex + "/StoneWall_Albedo.png", () => ProceduralTextures.Stone(GenTex, "StoneWall", 6, 3, new Color(0.6f, 0.56f, 0.5f), 0.0045f, true, 71));
            Gen(GenTex + "/Flagstone_Albedo.png", () => ProceduralTextures.Stone(GenTex, "Flagstone", 2, 2, new Color(0.36f, 0.34f, 0.31f), 0.005f, true, 83));
            Gen(GenTex + "/Plaster_Albedo.png", () => ProceduralTextures.Plaster(GenTex));
            Gen(GenTex + "/Fabric_Albedo.png", () => ProceduralTextures.Fabric(GenTex));
            Gen(GenTex + "/Banner_Red.png", () => ProceduralTextures.Banner(GenTex + "/Banner_Red.png", new Color(0.55f, 0.07f, 0.08f), new Color(0.92f, 0.74f, 0.3f), 0, 5));
            Gen(GenTex + "/Banner_Blue.png", () => ProceduralTextures.Banner(GenTex + "/Banner_Blue.png", new Color(0.08f, 0.2f, 0.5f), new Color(0.95f, 0.8f, 0.25f), 1, 6));
            Gen(GenTex + "/Banner_Green.png", () => ProceduralTextures.Banner(GenTex + "/Banner_Green.png", new Color(0.1f, 0.32f, 0.18f), new Color(0.9f, 0.88f, 0.8f), 2, 7));
            Gen(GenTex + "/Halo.png", () => ProceduralTextures.Halo(GenTex + "/Halo.png"));
            Gen(GenTex + "/Glow.png", () => ProceduralTextures.Glow(GenTex + "/Glow.png"));
            Gen(GenTex + "/GlowRect.png", () => ProceduralTextures.Save(GenTex + "/GlowRect.png", 256, 256, (x, y) =>
            {
                float u = Mathf.Abs((x + 0.5f) / 256f * 2f - 1f), v = Mathf.Abs((y + 0.5f) / 256f * 2f - 1f);
                float d = Mathf.Max(Mathf.Clamp01((u - 0.72f) / 0.28f), Mathf.Clamp01((v - 0.72f) / 0.28f));
                float a = (1f - d) * (1f - d);
                return new Color(1f, 1f, 1f, a);
            }));
            Gen(UITex + "/RoundedRect.png", () => ProceduralTextures.RoundedRect(UITex + "/RoundedRect.png", 128, 30f));
            Gen(UITex + "/Circle.png", () => ProceduralTextures.Circle(UITex + "/Circle.png", 128));
        }

        static void GenerateAudio(bool force)
        {
            if (force || !File.Exists(AudioDir + "/ui_select.wav")) AudioSynth.GenerateAll(AudioDir);
        }

        static void LoadAudio()
        {
            Audio.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                Audio[Path.GetFileNameWithoutExtension(path)] = clip;
                var ai = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = ai.defaultSampleSettings;
                bool loop = path.Contains("loop");
                s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                if (ai.defaultSampleSettings.loadType != s.loadType)
                {
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport();
                }
            }
        }

        static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        // ------------------------------------------------------------------ font

        static void CreateFont()
        {
            Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (Font) return;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular.ttf");
            if (!ttf) ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            fa.name = "Inter-Regular Dynamic SDF";
            AssetDatabase.CreateAsset(fa, FontPath);
            fa.atlasTextures[0].name = "Inter Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = "Inter Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            // попередньо додаємо латиницю, кирилицю (у т.ч. українські літери) та типографські знаки
            string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
                           "АБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯабвгґдеєжзиіїйклмнопрстуфхцчшщьюяЁёЪъЫыЭэ" +
                           "’‘“”«»—–…•·×№°§←→↑↓éèàüöäç";
            fa.TryAddCharacters(chars, out _);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ materials

        static Material GetOrCreate(string name, string shader)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (!m)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            m.shaderKeywords = new string[0];
            M[name] = m;
            return m;
        }

        public static Material Lit(string name, Color color, float smoothness, float metallic = 0f,
            Texture2D albedo = null, Texture2D normal = null, float normalScale = 1f, Vector2? tiling = null,
            Texture2D occlusion = null, Color? emission = null, bool emissive = false)
        {
            var m = GetOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_WorkflowMode", 1f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Cull", 2f);
            m.renderQueue = -1;
            m.SetOverrideTag("RenderType", "Opaque");
            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
            }
            if (occlusion)
            {
                m.SetTexture("_OcclusionMap", occlusion);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            var t = tiling ?? Vector2.one;
            m.SetTextureScale(BaseMap, t);
            m.SetTextureScale("_MainTex", t);
            if (emission.HasValue || emissive)
            {
                // URP 17 вмикає _EMISSION лише за наявності прапорця AnyEmissive (див. BaseShaderGUI.SetMaterialKeywords),
                // тому для матеріалів з підсвіткою (навіть з чорною емісією за замовчуванням) ставимо RealtimeEmissive
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission ?? Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        static Material Unlit(string name, Color color, Texture2D tex, bool transparent, bool additive)
        {
            var m = GetOrCreate(name, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            if (transparent) MakeTransparent(m, additive);
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void CreateMaterials()
        {
            M.Clear();
            // --- архітектура
            Lit("Floor_MarbleChecker", Color.white, 0.82f, 0f, Tex(GenTex + "/FloorChecker_Albedo.png"), Tex(GenTex + "/FloorChecker_Normal.png"), 0.6f, new Vector2(0.5f, 0.5f));
            Lit("Floor_Parquet", Color.white, 0.55f, 0f, Tex(GenTex + "/Parquet_Albedo.png"), Tex(GenTex + "/Parquet_Normal.png"), 0.8f, new Vector2(0.4f, 0.4f));
            Lit("Floor_Flagstone", Color.white, 0.35f, 0f, Tex(GenTex + "/Flagstone_Albedo.png"), Tex(GenTex + "/Flagstone_Normal.png"), 1.2f, new Vector2(0.33f, 0.33f));
            Lit("Wall_Burgundy", new Color(0.58f, 0.18f, 0.19f), 0.12f, 0f, Tex(GenTex + "/Plaster_Albedo.png"), Tex(GenTex + "/Plaster_Normal.png"), 0.6f, new Vector2(0.5f, 0.5f));
            Lit("Wall_Cream", new Color(0.88f, 0.84f, 0.76f), 0.15f, 0f, Tex(GenTex + "/Plaster_Albedo.png"), Tex(GenTex + "/Plaster_Normal.png"), 0.6f, new Vector2(0.5f, 0.5f));
            Lit("Wall_Stone", Color.white, 0.18f, 0f, Tex(GenTex + "/StoneWall_Albedo.png"), Tex(GenTex + "/StoneWall_Normal.png"), 1.3f, new Vector2(0.4f, 0.4f));
            Lit("Ceiling_White", new Color(0.93f, 0.92f, 0.9f), 0.1f, 0f, Tex(GenTex + "/Plaster_Albedo.png"), null, 1f, new Vector2(0.4f, 0.4f));
            Lit("Ceiling_LightPanel", new Color(0.95f, 0.95f, 0.93f), 0.3f, 0f, null, null, 1f, null, null, new Color(1f, 0.96f, 0.9f) * 1.6f);
            Lit("Trim_DarkWood", new Color(0.32f, 0.2f, 0.13f), 0.45f, 0f, Tex(GenTex + "/Parquet_Albedo.png"), Tex(GenTex + "/Parquet_Normal.png"), 0.5f, new Vector2(0.8f, 0.8f));
            Lit("Trim_Gold", new Color(0.86f, 0.68f, 0.33f), 0.62f, 1f);
            Lit("Marble_White", Color.white, 0.7f, 0f, Tex(GenTex + "/Marble_Albedo.png"), Tex(GenTex + "/Marble_Normal.png"), 0.5f, new Vector2(0.6f, 0.6f));
            Lit("Marble_Dark", new Color(0.22f, 0.22f, 0.24f), 0.75f, 0f, Tex(GenTex + "/Marble_Albedo.png"), Tex(GenTex + "/Marble_Normal.png"), 0.5f, new Vector2(0.6f, 0.6f));
            Lit("Stone_Pedestal", new Color(0.72f, 0.7f, 0.66f), 0.25f, 0f, Tex(GenTex + "/Flagstone_Albedo.png"), Tex(GenTex + "/Flagstone_Normal.png"), 1f, new Vector2(1f, 1f));
            Lit("Fabric_Red", new Color(0.55f, 0.06f, 0.08f), 0.15f, 0f, Tex(GenTex + "/Fabric_Albedo.png"), Tex(GenTex + "/Fabric_Normal.png"), 0.6f, new Vector2(2f, 2f));
            Lit("Fabric_Velvet", new Color(0.45f, 0.04f, 0.07f), 0.3f, 0f, Tex(GenTex + "/Fabric_Albedo.png"), null, 1f, new Vector2(6f, 6f));
            Lit("Metal_Brass", new Color(0.8f, 0.62f, 0.3f), 0.78f, 1f);
            Lit("Metal_Iron", new Color(0.18f, 0.18f, 0.19f), 0.45f, 1f);
            Lit("Door_Wood", new Color(0.4f, 0.25f, 0.15f), 0.4f, 0f, Tex(GenTex + "/Parquet_Albedo.png"), Tex(GenTex + "/Parquet_Normal.png"), 0.6f, new Vector2(0.7f, 0.7f));
            Lit("Plaque_Paper", new Color(0.94f, 0.92f, 0.87f), 0.2f);
            Lit("Plaque_Dark", new Color(0.09f, 0.09f, 0.1f), 0.5f, 0.3f);
            Lit("Torch_Flame", new Color(1f, 0.6f, 0.2f), 0.2f, 0f, null, null, 1f, null, null, new Color(1f, 0.55f, 0.15f) * 3f);
            Lit("Plant_Leaf", new Color(0.18f, 0.38f, 0.16f), 0.35f);
            Lit("Pot_Ceramic", new Color(0.75f, 0.73f, 0.7f), 0.6f);
            for (int i = 0; i < 3; i++)
            {
                string[] n = { "Red", "Blue", "Green" };
                var bm = Lit("Banner_" + n[i], Color.white, 0.12f, 0f, Tex($"{GenTex}/Banner_{n[i]}.png"), Tex(GenTex + "/Fabric_Normal.png"), 0.4f);
                bm.SetFloat("_Cull", 0f);
                bm.SetFloat("_AlphaClip", 1f);
                bm.SetFloat("_Cutoff", 0.5f);
                bm.EnableKeyword("_ALPHATEST_ON");
                bm.renderQueue = (int)RenderQueue.AlphaTest;
                bm.SetOverrideTag("RenderType", "TransparentCutout");
            }

            // --- експонати (емісія увімкнена для підсвітки)
            Lit("Frame_Gold", new Color(0.83f, 0.64f, 0.3f), 0.66f, 1f, null, null, 1f, null, null, null, true);
            Lit("Frame_Inner", new Color(0.12f, 0.08f, 0.05f), 0.4f, 0f);
            Lit("Exhibit_DavidMarble", new Color(0.93f, 0.91f, 0.87f), 0.42f, 0f, null,
                Tex(Models + "/David/DavidHead_Normal.jpg"), 1f, null, Tex(Models + "/David/DavidHead_Occlusion.jpg"), null, true);
            Lit("Exhibit_KnightArmor", Color.white, 0.55f, 0.6f, Tex(Models + "/Knight/Armor/KnightArmor_BaseColor.jpg"),
                Tex(Models + "/Knight/Armor/KnightArmor_Normal.jpg"), 1f, null, null, null, true);
            Lit("Exhibit_KnightSword", Color.white, 0.6f, 0.55f, Tex(Models + "/Knight/Sword/KnightSword_BaseColor.png"), null, 1f, null, null, null, true);
            Lit("Exhibit_KnightShield", Color.white, 0.4f, 0.25f, Tex(Models + "/Knight/Shield/KnightShield_BaseColor.png"), null, 1f, null, null, null, true);
            Lit("Exhibit_KnightSpear", Color.white, 0.5f, 0.4f, Tex(Models + "/Knight/Spear/KnightSpear_BaseColor.jpg"),
                Tex(Models + "/Knight/Spear/KnightSpear_Normal.jpg"), 1f, null, null, null, true);

            // --- робот-гід
            Lit("Robot_White", new Color(0.93f, 0.94f, 0.96f), 0.82f, 0f);
            Lit("Robot_Metal", new Color(0.55f, 0.57f, 0.62f), 0.78f, 1f);
            Lit("Robot_Light", new Color(0.05f, 0.08f, 0.1f), 0.9f, 0f, null, null, 1f, null, null, new Color(0.25f, 0.8f, 1f) * 2.2f);

            // --- ефекти
            // альфа матеріалу = рівень «у спокої»; при наведенні ExhibitHighlight підсилює її до haloAlpha
            Unlit("FX_Halo", new Color(1f, 0.85f, 0.55f, 0.12f), Tex(GenTex + "/Halo.png"), true, true);
            Unlit("FX_GlowRect", new Color(1f, 0.85f, 0.55f, 0.06f), Tex(GenTex + "/GlowRect.png"), true, true);
            Unlit("FX_Glow", new Color(0.35f, 0.85f, 1f, 0.6f), Tex(GenTex + "/Glow.png"), true, true);
            Unlit("FX_FlameGlow", new Color(1f, 0.55f, 0.2f, 0.7f), Tex(GenTex + "/Glow.png"), true, true);

            // --- картини
            PaintingTex.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Paintings }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var id = Path.GetFileNameWithoutExtension(path);
                var tex = Tex(path);
                PaintingTex[id] = tex;
                Lit("Painting_" + id, Color.white, 0.28f, 0f, tex);
            }
        }

        // ------------------------------------------------------------------ post processing

        static void CreateVolumeProfile()
        {
            string path = SettingsDir + "/MuseumVolumeProfile.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }

            var tone = Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.95f, 0.88f));
            var color = Add<ColorAdjustments>();
            color.postExposure.Override(0.25f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);
            var wb = Add<WhiteBalance>();
            wb.temperature.Override(6f);
            EditorUtility.SetDirty(profile);
            Volume = profile;
        }

        // ------------------------------------------------------------------ exhibit data

        static void CreateExhibitData()
        {
            Data.Clear();
            foreach (var def in ExhibitCatalog.All)
            {
                string path = $"{DataDir}/{def.id}.asset";
                var d = AssetDatabase.LoadAssetAtPath<ExhibitData>(path);
                if (!d)
                {
                    d = ScriptableObject.CreateInstance<ExhibitData>();
                    AssetDatabase.CreateAsset(d, path);
                }
                d.id = def.id;
                d.title = def.title;
                d.author = def.author;
                d.dateText = def.date;
                d.year = def.year;
                d.category = def.category;
                d.hall = def.hall;
                d.technique = def.technique;
                d.dimensions = def.dimensions;
                d.location = def.location;
                d.shortDescription = def.shortText;
                d.fullDescription = def.fullText;
                d.guideNarration = def.narration;
                d.facts = def.facts;
                d.keywords = def.keywords;
                d.previewImage = PaintingTex.TryGetValue(def.id, out var tex) ? tex : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/Thumbnails/{def.id}.png");
                EditorUtility.SetDirty(d);
                Data[def.id] = d;
            }
        }

        public static void SetThumbnail(string id, Texture2D tex)
        {
            if (Data.TryGetValue(id, out var d) && d.category != ExhibitCategory.Painting)
            {
                d.previewImage = tex;
                EditorUtility.SetDirty(d);
            }
        }

        public static IEnumerable<string> PaintingIds => PaintingTex.Keys.OrderBy(k => k);
    }
}
