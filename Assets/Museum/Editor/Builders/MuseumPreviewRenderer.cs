using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Рендеринг зображень без запуску Play Mode: мініатюри 3D-експонатів для інформаційної панелі,
    /// скриншоти сцени та «аркуш» поз робота-гіда (для перевірки й пояснювальної записки).
    /// </summary>
    public static class MuseumPreviewRenderer
    {
        public const string ThumbDir = MuseumAssets.Root + "/Textures/Thumbnails";
        public static string ScreenshotDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/Screenshots"));

        // ------------------------------------------------------------------ rendering core

        public static Texture2D Render(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        static Camera MakeCamera(string name, float fov, bool post)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 100f;
            cam.allowHDR = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = post;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static void SavePng(Texture2D tex, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        // ------------------------------------------------------------------ thumbnails

        public static void RenderExhibitThumbnails(Quaternion correction)
        {
            var items = new (string id, string model, string mat, float yaw, float pitch)[]
            {
                ("david_head", "/David/DavidHead.fbx", "Exhibit_DavidMarble", 25f, 8f),
                ("knight_armor", "/Knight/Armor/KnightArmor.fbx", "Exhibit_KnightArmor", 25f, 5f),
                ("knight_sword", "/Knight/Sword/KnightSword.fbx", "Exhibit_KnightSword", 15f, 0f),
                ("knight_shield", "/Knight/Shield/KnightShield.fbx", "Exhibit_KnightShield", 20f, 5f),
                ("knight_spear", "/Knight/Spear/KnightSpear.fbx", "Exhibit_KnightSpear", 10f, 0f),
            };

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.55f, 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.33f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.1f);
            RenderSettings.skybox = null;

            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.6f;
            key.color = new Color(1f, 0.95f, 0.88f);
            key.transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.9f;
            rim.color = new Color(0.7f, 0.8f, 1f);
            rim.transform.rotation = Quaternion.Euler(20f, 160f, 0f);

            var cam = MakeCamera("ThumbCamera", 30f, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
            Directory.CreateDirectory(ThumbDir);

            foreach (var it in items)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MuseumAssets.Models + it.model);
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.rotation = Quaternion.Euler(0f, it.yaw, 0f) * correction;
                var mat = MuseumAssets.M[it.mat];
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                var b = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.92f;
                // модель після корекції дивиться в +Z, тож камера стоїть спереду (трохи згори)
                cam.transform.position = b.center + Quaternion.Euler(-it.pitch, 0f, 0f) * Vector3.forward * dist;
                cam.transform.LookAt(b.center);
                var tex = Render(cam, 512, 512);
                string path = $"{ThumbDir}/{it.id}.png";
                SavePng(tex, path);
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(go);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp)
                {
                    ti.mipmapEnabled = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                MuseumAssets.SetThumbnail(it.id, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(key.gameObject);
            UnityEngine.Object.DestroyImmediate(rim.gameObject);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ screenshots

        [MenuItem("Virtual Museum/Render Preview Screenshots", priority = 20)]
        public static void RenderScreenshotsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RenderScreenshots();
            EditorUtility.RevealInFinder(ScreenshotDir);
        }

        public static void RenderScreenshotsBatch()
        {
            try
            {
                RenderScreenshots();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void RenderScreenshots()
        {
            var scene = EditorSceneManager.OpenScene(MuseumSceneBuilder.ScenePath, OpenSceneMode.Single);
            var cam = MakeCamera("ScreenshotCamera", 70f, true);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            string dir = ScreenshotDir;
            Directory.CreateDirectory(dir);
            // ховаємо XR-риг (контролери), щоб він не потрапляв у кадр
            var origin = UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin) origin.transform.root.gameObject.SetActive(false);

            void Shot(string name, Vector3 pos, Vector3 look, float fov = 70f, int w = 1600, int h = 900)
            {
                cam.fieldOfView = fov;
                cam.transform.position = pos;
                cam.transform.LookAt(look);
                var tex = Render(cam, w, h);
                SavePng(tex, Path.Combine(dir, name + ".png"));
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log("[MuseumPreview] " + name);
            }

            Shot("01_lobby", new Vector3(0f, 1.65f, -7.4f), new Vector3(0f, 2.1f, -1f), 75f);
            Shot("02_art_hall", new Vector3(-3.2f, 1.7f, -0.2f), new Vector3(-6.5f, 1.7f, 7f), 75f);
            Shot("03_art_hall_west", new Vector3(-2.2f, 1.7f, 2.6f), new Vector3(-11f, 1.9f, 5.2f), 75f);
            Shot("04_knight_hall", new Vector3(3.4f, 1.7f, -0.3f), new Vector3(6.5f, 1.4f, 7f), 75f);
            Shot("05_david", new Vector3(-4.6f, 1.6f, 2.4f), new Vector3(-5.5f, 1.55f, 4.4f), 50f);
            Shot("06_mona_lisa", new Vector3(-4.7f, 1.6f, 8.0f), new Vector3(-5.6f, 1.6f, 10f), 55f);
            Shot("07_armor", new Vector3(4.6f, 1.5f, 5.0f), new Vector3(5.5f, 1.25f, 7.4f), 55f);
            Shot("08_weapons", new Vector3(5.5f, 1.6f, 0.2f), new Vector3(5.5f, 1.0f, 3.6f), 70f);

            // вигляд згори без стелі
            var ceiling = GameObject.Find("Environment/Ceiling");
            var lightingRoot = GameObject.Find("Lighting");
            if (ceiling) ceiling.SetActive(false);
            Shot("09_overview", new Vector3(0f, 17f, -12.5f), new Vector3(0f, 0f, 1.5f), 60f);
            if (ceiling) ceiling.SetActive(true);

            // інформаційна панель та репліка гіда (стан, як під час взаємодії)
            var panel = UnityEngine.Object.FindAnyObjectByType<ExhibitInfoPanel>();
            var mona = UnityEngine.Object.FindObjectsByType<Exhibit>(FindObjectsInactive.Exclude).FirstOrDefault(e => e.data && e.data.id == "mona_lisa");
            var guide = UnityEngine.Object.FindAnyObjectByType<MuseumGuide>();
            if (panel && mona)
            {
                var camPos = new Vector3(-5.2f, 1.6f, 7.3f);
                panel.Show(mona);
                panel.transform.rotation = Quaternion.LookRotation(Flat(panel.transform.position - camPos));
                panel.canvas.enabled = true;
                panel.canvasGroup.alpha = 1f;
                panel.card.localScale = Vector3.one;
                if (guide && mona.guidePoint)
                {
                    guide.transform.position = new Vector3(mona.guidePoint.position.x, MuseumSceneBuilder.GuideHoverHeight, mona.guidePoint.position.z);
                    guide.transform.rotation = Quaternion.LookRotation(Flat(camPos - guide.transform.position));
                    guide.bubble.Show(mona.data.guideNarration, 3f);
                    guide.bubble.RevealAll();
                    guide.bubble.canvas.enabled = true;
                    guide.bubble.canvasGroup.alpha = 1f;
                    guide.bubble.transform.rotation = Quaternion.LookRotation(Flat(guide.bubble.transform.position - camPos));
                }
                Shot("10_interaction", camPos, new Vector3(-5.0f, 1.65f, 10f), 78f);
            }

            RenderGuideSheet(cam, guide);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            // сцену не зберігаємо - зміни були лише для знімків
            EditorSceneManager.OpenScene(MuseumSceneBuilder.ScenePath, OpenSceneMode.Single);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
        }

        /// <summary>Контактний аркуш поз гіда (кадр із кожної анімації).</summary>
        static void RenderGuideSheet(Camera cam, MuseumGuide guide)
        {
            if (!guide || !guide.animator) return;
            var ctrl = guide.animator.runtimeAnimatorController;
            if (!ctrl) return;
            var clips = ctrl.animationClips;
            var times = new Dictionary<string, float>
            {
                { "Guide_Idle", 1.0f }, { "Guide_Talk", 0.55f }, { "Guide_Listen", 1.0f }, { "Guide_Wave", 1.1f },
                { "Guide_Point", 1.2f }, { "Guide_Confused", 0.95f }, { "Guide_Fly", 0.4f }
            };
            var labels = new Dictionary<string, string>
            {
                { "Guide_Idle", "Idle" }, { "Guide_Talk", "Talk" }, { "Guide_Listen", "Listen" }, { "Guide_Wave", "Wave" },
                { "Guide_Point", "Point" }, { "Guide_Confused", "Confused" }, { "Guide_Fly", "Fly" }
            };

            // ізольоване місце для фотосесії гіда: лобі, обличчям до камери
            var gpos = new Vector3(-3.5f, 1.35f, -5.5f);
            guide.transform.SetPositionAndRotation(gpos, Quaternion.LookRotation(Vector3.back));
            if (guide.bubble) guide.bubble.canvas.enabled = false;
            var camPos = gpos + new Vector3(0.95f, 0.12f, -2.2f);
            cam.fieldOfView = 40f;

            const int cell = 480;
            var ordered = clips.Where(c => times.ContainsKey(c.name)).OrderBy(c => Array.IndexOf(times.Keys.ToArray(), c.name)).ToList();
            int cols = 4, rows = Mathf.CeilToInt(ordered.Count / (float)cols);
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            var fill = Enumerable.Repeat(new Color32(20, 20, 24, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(fill);
            var root = guide.animator.gameObject;
            for (int i = 0; i < ordered.Count; i++)
            {
                var clip = ordered[i];
                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(root, clip, times[clip.name]);
                AnimationMode.EndSampling();
                cam.transform.position = camPos;
                cam.transform.LookAt(gpos + Vector3.down * 0.05f);
                var tex = Render(cam, cell, cell);
                AnimationMode.StopAnimationMode();
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels(cx * cell, cy * cell, cell, cell, tex.GetPixels());
                SavePng(tex, Path.Combine(ScreenshotDir, $"guide_{labels[clip.name].ToLowerInvariant()}.png"));
                UnityEngine.Object.DestroyImmediate(tex);
            }
            sheet.Apply();
            SavePng(sheet, Path.Combine(ScreenshotDir, "11_guide_animations.png"));
            UnityEngine.Object.DestroyImmediate(sheet);
        }
    }
}
