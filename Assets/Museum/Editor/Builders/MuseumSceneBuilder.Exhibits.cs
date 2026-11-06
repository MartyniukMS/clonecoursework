using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VirtualMuseum.EditorTools
{
    /// <summary>Побудова інтерактивних експонатів: картини, скульптура, обладунок та предмети, які можна взяти в руки.</summary>
    public static partial class MuseumSceneBuilder
    {
        static readonly Color SpotColor = new Color(1f, 0.91f, 0.78f);
        const string ExhibitPrefabDir = PrefabDir + "/Exhibits";

        static void BuildExhibits(Transform root)
        {
            System.IO.Directory.CreateDirectory(ExhibitPrefabDir);
            var art = Go("ArtHall", root, Vector3.zero).transform;
            var knight = Go("KnightHall", root, Vector3.zero).transform;

            Painting(art, "starry_night", new Vector3(-8.6f, 1.75f, ZMax), 180f, 1.05f);
            Painting(art, "mona_lisa", new Vector3(-5.5f, 1.75f, ZMax), 180f, 1.2f);
            Painting(art, "pearl_earring", new Vector3(-2.6f, 1.7f, ZMax), 180f, 0.95f);
            Painting(art, "ninth_wave", new Vector3(XMin, 2.05f, 4.5f), 90f, 1.9f, 2.0f);
            Painting(art, "great_wave", new Vector3(-0.15f, 1.7f, 2.6f), -90f, 0.72f);
            Painting(art, "moonlit_dnieper", new Vector3(-0.15f, 1.85f, 6.6f), -90f, 1.25f);
            Statue(art, "david_head", MuseumAssets.Models + "/David/DavidHead.fbx", M["Exhibit_DavidMarble"], new Vector3(-5.5f, 0f, 4.4f), 180f, false);

            Statue(knight, "knight_armor", MuseumAssets.Models + "/Knight/Armor/KnightArmor.fbx", M["Exhibit_KnightArmor"], new Vector3(5.5f, 0f, 7.4f), 180f, true);
            Grabbable(knight, "knight_sword", MuseumAssets.Models + "/Knight/Sword/KnightSword.fbx", M["Exhibit_KnightSword"], new Vector3(2.8f, 0f, 4.0f), 155f, 0.78f, 0.5f, 0f, true);
            Grabbable(knight, "knight_spear", MuseumAssets.Models + "/Knight/Spear/KnightSpear.fbx", M["Exhibit_KnightSpear"], new Vector3(5.5f, 0f, 2.9f), 180f, 0.3f, 0.45f, 0f, true);
            Grabbable(knight, "knight_shield", MuseumAssets.Models + "/Knight/Shield/KnightShield.fbx", M["Exhibit_KnightShield"], new Vector3(8.2f, 0f, 4.0f), 205f, 0.62f, 0.6f, -8f, false);
        }

        // ------------------------------------------------------------------ shell & finish

        static (GameObject go, Exhibit ex) Shell(Transform parent, string id, Vector3 pos, float yaw)
        {
            var go = Go("Exhibit_" + id, parent, pos, Quaternion.Euler(0f, yaw, 0f));
            var ex = go.AddComponent<Exhibit>();
            ex.data = MuseumAssets.Data[id];
            return (go, ex);
        }

        static void Finish(GameObject go, Exhibit ex, XRBaseInteractable interactable, Renderer[] glow, Renderer halo, Light spot)
        {
            ex.interactable = interactable;
            var hl = go.AddComponent<ExhibitHighlight>();
            hl.glowRenderers = glow;
            hl.haloRing = halo;
            hl.spotLight = spot;
            // ореол картини (на стіні) м'якший, ніж кільце на підлозі
            hl.haloAlpha = ex.data.category == ExhibitCategory.Painting ? 0.35f : 0.7f;
            hl.idleHaloLevel = 0.17f;
            ex.highlight = hl;
            Exhibits.Add(ex);
            if (ex.viewPoint) ViewPoints.Add((ex.viewPoint.position, ex.FocusPosition));
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"{ExhibitPrefabDir}/{go.name}.prefab", InteractionMode.AutomatedAction);
        }

        static Renderer Halo(Transform parent, float size)
        {
            var go = Go("HaloRing", parent, new Vector3(0f, 0.012f, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.FlatQuad(size);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = M["FX_Halo"];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static Light Spot(Transform parent, Vector3 localPos, Vector3 localTarget, float halfSize, float intensityScale = 1f)
        {
            float dist = Vector3.Distance(localPos, localTarget);
            float angle = Mathf.Clamp(2f * Mathf.Atan((halfSize + 0.15f) / dist) * Mathf.Rad2Deg * 1.2f, 18f, 70f);
            return AddLight("Spotlight", parent, localPos, LightType.Spot, SpotColor, 1.1f * dist * dist * intensityScale, dist + 2.5f, angle, localTarget);
        }

        /// <summary>Музейна етикетка (табличка з назвою, автором і датою).</summary>
        static void Plaque(Transform parent, Vector3 localPos, Quaternion localRot, ExhibitData d)
        {
            var p = Go("Plaque", parent, localPos, localRot).transform;
            Box("Plate", p, new Vector3(0f, 0f, 0.006f), new Vector3(0.32f, 0.18f, 0.012f), M["Plaque_Paper"], false, true, false, false);
            Box("Edge", p, new Vector3(0f, 0f, 0.003f), new Vector3(0.335f, 0.195f, 0.006f), M["Trim_Gold"], false, true, false, false);
            var canvas = UIFactory.WorldCanvas("Label", p, new Vector2(300f, 160f), 0.001f, false);
            canvas.transform.localPosition = new Vector3(0f, 0f, 0.0125f);
            canvas.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var dark = new Color(0.12f, 0.1f, 0.08f);
            var title = UIFactory.Text("Title", canvas.transform, d.title, 24f, dark, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.Place(title.rectTransform, 14f, 10f, 272f, 64f);
            title.enableAutoSizing = true;
            title.fontSizeMin = 14f;
            title.fontSizeMax = 24f;
            var author = UIFactory.Text("Author", canvas.transform, d.author, 16f, new Color(0.3f, 0.26f, 0.2f), TextAlignmentOptions.TopLeft, FontStyles.Italic);
            UIFactory.Place(author.rectTransform, 14f, 78f, 272f, 24f);
            var meta = UIFactory.Text("Meta", canvas.transform, $"{d.dateText}\n{d.technique}", 13f, new Color(0.35f, 0.32f, 0.28f));
            UIFactory.Place(meta.rectTransform, 14f, 104f, 272f, 50f);
        }

        static void Stanchions(Transform parent, float radius, int count, float startAngle = 0f)
        {
            var root = Go("Stanchions", parent, Vector3.zero).transform;
            var brass = M["Metal_Brass"];
            var rope = M["Fabric_Velvet"];
            var pts = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                float a = (startAngle + i * 360f / count) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                pts.Add(p);
                var post = Go($"Post_{i}", root, p).transform;
                Cylinder("Base", post, Vector3.zero, 0.14f, 0.03f, brass, false, 24);
                Cylinder("Pole", post, Vector3.zero, 0.025f, 0.92f, brass, true, 16);
                Sphere("Top", post, new Vector3(0f, 0.95f, 0f), 0.07f, brass);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 a = pts[i] + Vector3.up * 0.86f, b = pts[(i + 1) % count] + Vector3.up * 0.86f;
                Vector3 mid = (a + b) * 0.5f + Vector3.down * 0.06f;
                float len = Vector3.Distance(a, b);
                var seg = Box($"Rope_{i}", root, mid, new Vector3(0.035f, 0.035f, len), rope, true, true, false, false);
                seg.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
                seg.GetComponent<BoxCollider>().size = new Vector3(0.05f, 0.9f, len);
                seg.GetComponent<BoxCollider>().center = new Vector3(0f, -0.4f, 0f);
            }
        }

        static BoxCollider FitCollider(GameObject holder, GameObject model, float padding = 0.02f)
        {
            var b = RendererBounds(model);
            var bc = holder.AddComponent<BoxCollider>();
            // межі моделі в локальних координатах власника колайдера (модель обертається лише навколо Y)
            var corners = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                corners.Add(holder.transform.InverseTransformPoint(c));
            }
            Vector3 mn = corners[0], mx = corners[0];
            foreach (var c in corners)
            {
                mn = Vector3.Min(mn, c);
                mx = Vector3.Max(mx, c);
            }
            bc.center = (mn + mx) * 0.5f;
            bc.size = (mx - mn) + Vector3.one * padding;
            return bc;
        }

        // ------------------------------------------------------------------ painting

        static void Painting(Transform parent, string id, Vector3 wallPoint, float yaw, float height, float viewDist = 2.3f)
        {
            if (!MuseumAssets.PaintingTex.TryGetValue(id, out var tex))
            {
                Debug.LogWarning($"[MuseumBuilder] Немає зображення картини '{id}' у {MuseumAssets.Paintings}");
                return;
            }
            float h = height, w = height * tex.width / tex.height;
            var (go, ex) = Shell(parent, id, wallPoint, yaw);
            var t = go.transform;
            float fw = Mathf.Clamp(0.05f + 0.03f * Mathf.Max(w, h), 0.07f, 0.15f);
            const float depth = 0.07f;

            var frame = Go("Frame", t, Vector3.zero).transform;
            var gold = M["Frame_Gold"];
            var bars = new List<Renderer>
            {
                Box("Top", frame, new Vector3(0f, h * 0.5f + fw * 0.5f, depth * 0.5f), new Vector3(w + 2f * fw, fw, depth), gold, false, true, false, false).GetComponent<Renderer>(),
                Box("Bottom", frame, new Vector3(0f, -h * 0.5f - fw * 0.5f, depth * 0.5f), new Vector3(w + 2f * fw, fw, depth), gold, false, true, false, false).GetComponent<Renderer>(),
                Box("Left", frame, new Vector3(w * 0.5f + fw * 0.5f, 0f, depth * 0.5f), new Vector3(fw, h, depth), gold, false, true, false, false).GetComponent<Renderer>(),
                Box("Right", frame, new Vector3(-w * 0.5f - fw * 0.5f, 0f, depth * 0.5f), new Vector3(fw, h, depth), gold, false, true, false, false).GetComponent<Renderer>()
            };
            // внутрішній багет
            float lip = 0.018f;
            bars.Add(Box("LipTop", frame, new Vector3(0f, h * 0.5f - lip * 0.5f, 0.032f), new Vector3(w, lip, 0.012f), gold, false, false, false, false).GetComponent<Renderer>());
            bars.Add(Box("LipBottom", frame, new Vector3(0f, -h * 0.5f + lip * 0.5f, 0.032f), new Vector3(w, lip, 0.012f), gold, false, false, false, false).GetComponent<Renderer>());
            bars.Add(Box("LipLeft", frame, new Vector3(w * 0.5f - lip * 0.5f, 0f, 0.032f), new Vector3(lip, h, 0.012f), gold, false, false, false, false).GetComponent<Renderer>());
            bars.Add(Box("LipRight", frame, new Vector3(-w * 0.5f + lip * 0.5f, 0f, 0.032f), new Vector3(lip, h, 0.012f), gold, false, false, false, false).GetComponent<Renderer>());
            Box("Backing", frame, new Vector3(0f, 0f, 0.012f), new Vector3(w + 0.02f, h + 0.02f, 0.024f), M["Frame_Inner"], false, true, false, false);

            var canvas = Go("Canvas", t, new Vector3(0f, 0f, 0.026f));
            canvas.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Canvas(w, h);
            canvas.AddComponent<MeshRenderer>().sharedMaterial = M["Painting_" + id];

            var glowGo = Go("HaloGlow", t, new Vector3(0f, 0f, 0.004f));
            glowGo.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Canvas(w + 2f * fw + 0.8f, h + 2f * fw + 0.8f);
            var glow = glowGo.AddComponent<MeshRenderer>();
            glow.sharedMaterial = M["FX_GlowRect"];
            glow.shadowCastingMode = ShadowCastingMode.Off;

            var inter = Go("Interactable", t, Vector3.zero);
            var bc = inter.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0f, depth * 0.5f);
            bc.size = new Vector3(w + 2f * fw, h + 2f * fw, depth + 0.04f);
            var simple = inter.AddComponent<XRSimpleInteractable>();

            // прожектор під кутом ~45° до стіни: рівномірне освітлення полотна без відблисків
            var spot = Spot(t, new Vector3(0f, 4.6f - wallPoint.y, 2.4f), Vector3.zero, Mathf.Max(w, h) * 0.5f + fw, Mathf.Lerp(1.6f, 2.2f, Mathf.InverseLerp(0.8f, 3f, w)));

            Plaque(t, new Vector3(-(w * 0.5f + fw + 0.24f), 1.38f - wallPoint.y, 0f), Quaternion.identity, ex.data);

            ex.focusPoint = Go("FocusPoint", t, new Vector3(0f, 0f, 0.05f)).transform;
            ex.guidePoint = Go("GuidePoint", t, new Vector3(-(w * 0.5f + 1.0f), 1.35f - wallPoint.y, 1.3f)).transform;
            ex.infoPanelAnchor = Go("InfoPanelAnchor", t, new Vector3(w * 0.5f + fw + 0.42f, 1.45f - wallPoint.y, 0.95f), Quaternion.Euler(0f, 180f, 0f)).transform;
            ex.viewPoint = Go("ViewPoint", t, new Vector3(0f, -wallPoint.y, viewDist), Quaternion.Euler(0f, 180f, 0f)).transform;

            Finish(go, ex, simple, bars.ToArray(), glow, spot);
        }

        // ------------------------------------------------------------------ statue / armor (turntable)

        static void Statue(Transform parent, string id, string modelPath, Material mat, Vector3 pos, float yaw, bool lowPlatform)
        {
            var (go, ex) = Shell(parent, id, pos, yaw);
            var t = go.transform;
            var ped = Go("Pedestal", t, Vector3.zero).transform;
            float top;
            float ringRadius;
            if (lowPlatform)
            {
                var plat = Cylinder("Platform", ped, Vector3.zero, 0.78f, 0.22f, M["Marble_Dark"], false, 48, true);
                var pbc = plat.AddComponent<BoxCollider>();
                pbc.center = new Vector3(0f, 0.11f, 0f);
                pbc.size = new Vector3(1.4f, 0.22f, 1.4f);
                Cylinder("Velvet", ped, new Vector3(0f, 0.22f, 0f), 0.72f, 0.012f, M["Fabric_Velvet"], false, 48, true);
                Cylinder("Trim", ped, new Vector3(0f, 0.2f, 0f), 0.8f, 0.025f, M["Trim_Gold"], false, 48, true);
                top = 0.232f;
                ringRadius = 1.35f;
            }
            else
            {
                Box("Plinth", ped, new Vector3(0f, 0.07f, 0f), new Vector3(0.95f, 0.14f, 0.95f), M["Marble_Dark"], true, true, false);
                Box("Column", ped, new Vector3(0f, 0.64f, 0f), new Vector3(0.7f, 1.0f, 0.7f), M["Marble_White"], true, true, false);
                Box("Cap", ped, new Vector3(0f, 1.17f, 0f), new Vector3(0.82f, 0.06f, 0.82f), M["Marble_Dark"], true, true, false);
                top = 1.2f;
                ringRadius = 1.3f;
            }

            var inter = Go("Interactable", t, new Vector3(0f, top, 0f));
            var turn = Go("Turntable", inter.transform, Vector3.zero);
            var model = InstantiateModel(modelPath, turn.transform, mat);
            var bounds = RendererBounds(model);
            FitCollider(inter, model);
            var simple = inter.AddComponent<XRSimpleInteractable>();
            var tt = go.AddComponent<ExhibitTurntable>();
            tt.exhibit = ex;
            tt.target = turn.transform;
            tt.speed = 16f;

            Stanchions(t, ringRadius, 8, 22.5f);
            var halo = Halo(t, lowPlatform ? 2.05f : 1.75f);
            float modelH = bounds.size.y;
            var focus = new Vector3(0f, top + modelH * (lowPlatform ? 0.62f : 0.5f), 0f);
            var spot = Spot(t, new Vector3(0f, 4.6f, 1.5f), focus, Mathf.Max(modelH, bounds.size.x) * 0.5f, 1.1f);
            // невеликий контровий прожектор ззаду - підкреслює силует
            AddLight("RimLight", t, new Vector3(0.8f, 4.2f, -1.6f), LightType.Spot, new Color(0.8f, 0.85f, 1f), 3.5f, 7f, 28f, focus);

            if (lowPlatform)
            {
                var lectern = Go("Lectern", t, new Vector3(0f, 0f, 1.05f)).transform;
                Box("Post", lectern, new Vector3(0f, 0.45f, 0f), new Vector3(0.06f, 0.9f, 0.06f), M["Metal_Brass"], true, true, false, false);
                Box("Foot", lectern, new Vector3(0f, 0.01f, 0f), new Vector3(0.3f, 0.02f, 0.3f), M["Metal_Brass"], false, true, false, false);
                Plaque(lectern, new Vector3(0f, 0.95f, 0.02f), Quaternion.Euler(-30f, 0f, 0f), ex.data);
            }
            else
            {
                Plaque(t, new Vector3(0f, 0.78f, 0.351f), Quaternion.Euler(-8f, 0f, 0f), ex.data);
            }

            ex.focusPoint = Go("FocusPoint", t, focus).transform;
            ex.guidePoint = Go("GuidePoint", t, new Vector3(-1.9f, 0f, 1.2f)).transform;
            ex.infoPanelAnchor = Go("InfoPanelAnchor", t, new Vector3(1.3f, 1.45f, 1.8f), Quaternion.Euler(0f, 180f, 0f)).transform;
            ex.viewPoint = Go("ViewPoint", t, new Vector3(0f, 0f, lowPlatform ? 2.7f : 2.5f), Quaternion.Euler(0f, 180f, 0f)).transform;

            Finish(go, ex, simple, model.GetComponentsInChildren<Renderer>(), halo, spot);
        }

        // ------------------------------------------------------------------ grabbable items

        static void Grabbable(Transform parent, string id, string modelPath, Material mat, Vector3 pos, float yaw,
            float pedestalH, float pedestalSize, float tiltX, bool holder)
        {
            var (go, ex) = Shell(parent, id, pos, yaw);
            var t = go.transform;
            var ped = Go("Pedestal", t, Vector3.zero).transform;
            Box("Plinth", ped, new Vector3(0f, 0.05f, 0f), new Vector3(pedestalSize + 0.12f, 0.1f, pedestalSize + 0.12f), M["Marble_Dark"], true, true, false);
            Box("Body", ped, new Vector3(0f, pedestalH * 0.5f, 0f), new Vector3(pedestalSize, pedestalH, pedestalSize), M["Stone_Pedestal"], true, true, false);
            Box("Cap", ped, new Vector3(0f, pedestalH - 0.015f, 0f), new Vector3(pedestalSize + 0.05f, 0.03f, pedestalSize + 0.05f), M["Marble_Dark"], true, true, false);
            float top = pedestalH;
            if (holder)
            {
                Box("Holder", ped, new Vector3(0f, top + 0.04f, 0f), new Vector3(0.16f, 0.08f, 0.16f), M["Metal_Iron"], false, true, false);
                top += 0.02f;
            }
            else
            {
                Box("Stand", ped, new Vector3(0f, top + 0.02f, -0.06f), new Vector3(0.4f, 0.04f, 0.12f), M["Trim_DarkWood"], false, true, false);
                top += 0.01f;
            }

            var item = Go("Interactable", t, new Vector3(0f, top, 0f));
            var model = InstantiateModel(modelPath, item.transform, mat);
            model.transform.localRotation = Quaternion.Euler(tiltX, 0f, 0f) * _modelCorrection;
            var bounds = RendererBounds(model);
            var rb = item.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            FitCollider(item, model);
            var grab = item.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.retainTransformParent = true;
            var ret = item.AddComponent<ExhibitReturnHome>();
            ret.delay = 1.5f;

            var halo = Halo(t, pedestalSize + 1.1f);
            float modelH = bounds.size.y;
            var focus = new Vector3(0f, top + modelH * 0.5f, 0f);
            var spot = Spot(t, new Vector3(0f, 4.6f, 1.4f), focus, Mathf.Max(modelH, 0.5f) * 0.5f, 0.95f);
            Plaque(t, new Vector3(0f, pedestalH * 0.55f, pedestalSize * 0.5f + 0.002f), Quaternion.Euler(-6f, 0f, 0f), ex.data);

            ex.focusPoint = Go("FocusPoint", t, focus).transform;
            ex.guidePoint = Go("GuidePoint", t, new Vector3(-1.45f, 0f, 1.1f)).transform;
            ex.infoPanelAnchor = Go("InfoPanelAnchor", t, new Vector3(0.95f, 1.45f, 1.15f), Quaternion.Euler(0f, 180f, 0f)).transform;
            ex.viewPoint = Go("ViewPoint", t, new Vector3(0f, 0f, 2.0f), Quaternion.Euler(0f, 180f, 0f)).transform;

            Finish(go, ex, grab, model.GetComponentsInChildren<Renderer>(), halo, spot);
        }
    }
}
