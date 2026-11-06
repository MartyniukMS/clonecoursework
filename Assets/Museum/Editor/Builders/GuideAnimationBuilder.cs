using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Генерує анімації робота-гіда (AnimationClip) та Animator Controller зі станами.
    /// Пози задаються у «просторі робота» (вперед/вгору/праворуч) через цільові напрямки
    /// плеча та передпліччя, тому не залежать від осей імпорту моделі.
    /// </summary>
    public static class GuideAnimationBuilder
    {
        public const string Dir = "Assets/Museum/Animations/Guide";
        public const string ControllerPath = Dir + "/GuideAnimator.controller";
        const float Fps = 30f;

        public static readonly string[] ClipNames = { "Idle", "Talk", "Listen", "Wave", "Point", "Confused", "Fly" };

        // ------------------------------------------------------------------ rig

        public class Pose
        {
            public Quaternion body = Quaternion.identity;
            public Quaternion neck = Quaternion.identity;
            public Vector3 bodyOffset;
            public Vector3 upR, foR, upL, foL;
            public float wristR, wristL;
        }

        public class Rig
        {
            public Transform root, body, neck, lens, shL, shR, elL, elR, wrL, wrR;
            public Vector3 F, U, R;
            public Vector3 upRestR, upRestL, foRestR, foRestL;
            public Vector3 bodyRestLocalPos;
            public Transform[] joints;
            readonly Dictionary<Transform, Quaternion> _restLocal = new Dictionary<Transform, Quaternion>();
            readonly Dictionary<Transform, Quaternion> _restWorld = new Dictionary<Transform, Quaternion>();

            public Rig(Transform modelRoot)
            {
                root = modelRoot;
                body = Find("Body");
                neck = Find("Neck");
                lens = Find("Lens");
                var s1 = Find("Shoulder_R");
                var s2 = Find("Shoulder_L");
                F = lens.position - body.position;
                F.y = 0f;
                F.Normalize();
                U = Vector3.up;
                R = Vector3.Cross(U, F);
                // визначаємо праву руку геометрично (на випадок інших осей імпорту)
                if (Vector3.Dot(s1.position - body.position, R) < 0f)
                {
                    (s1, s2) = (s2, s1);
                    Debug.LogWarning("[GuideAnimation] Shoulder_R лежить зліва від робота - сторони поміняно місцями.");
                }
                shR = s1;
                shL = s2;
                string sr = shR.name.Substring(shR.name.Length - 2), sl = shL.name.Substring(shL.name.Length - 2);
                elR = Find("Elbow" + sr);
                elL = Find("Elbow" + sl);
                wrR = Find("Wrist" + sr);
                wrL = Find("Wrist" + sl);
                joints = new[] { body, neck, shR, elR, wrR, shL, elL, wrL };
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    _restLocal[t] = t.localRotation;
                    _restWorld[t] = t.rotation;
                }
                bodyRestLocalPos = body.localPosition;
                upRestR = (elR.position - shR.position).normalized;
                upRestL = (elL.position - shL.position).normalized;
                foRestR = (wrR.position - elR.position).normalized;
                foRestL = (wrL.position - elL.position).normalized;
            }

            Transform Find(string name)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
                throw new Exception($"[GuideAnimation] У моделі робота не знайдено вузол '{name}'");
            }

            public Vector3 V(float f, float u, float r) => (F * f + U * u + R * r).normalized;
            public Vector3 Side(float f, float u, float r, float s) => V(f, u, r * s);

            public Quaternion Q(float pitch, float yaw, float roll) =>
                Quaternion.AngleAxis(yaw, U) * Quaternion.AngleAxis(pitch, R) * Quaternion.AngleAxis(roll, F);

            public Vector3 Rot(Vector3 dir, Vector3 axis, float deg) => Quaternion.AngleAxis(deg, axis) * dir;

            public Pose RestPose() => new Pose { upR = upRestR, foR = foRestR, upL = upRestL, foL = foRestL };

            public Dictionary<Transform, Quaternion> Absolute(Pose p)
            {
                var a = new Dictionary<Transform, Quaternion>();
                a[body] = p.body;
                a[neck] = p.body * p.neck;
                a[shR] = p.body * Quaternion.FromToRotation(upRestR, p.upR);
                a[shL] = p.body * Quaternion.FromToRotation(upRestL, p.upL);
                a[elR] = p.body * Quaternion.FromToRotation(foRestR, p.foR);
                a[elL] = p.body * Quaternion.FromToRotation(foRestL, p.foL);
                a[wrR] = a[elR] * Quaternion.AngleAxis(p.wristR, foRestR);
                a[wrL] = a[elL] * Quaternion.AngleAxis(p.wristL, foRestL);
                return a;
            }

            Quaternion WorldNow(Transform t, Dictionary<Transform, Quaternion> abs)
            {
                if (t == null || t == root) return root.rotation;
                if (abs.TryGetValue(t, out var a)) return a * _restWorld[t];
                return WorldNow(t.parent, abs) * _restLocal[t];
            }

            public Quaternion Local(Transform j, Dictionary<Transform, Quaternion> abs) =>
                Quaternion.Inverse(WorldNow(j.parent, abs)) * (abs[j] * _restWorld[j]);

            public Vector3 BodyLocalPosition(Pose p) =>
                bodyRestLocalPos + (body.parent ? body.parent.InverseTransformVector(p.bodyOffset) : p.bodyOffset);

            /// <summary>Застосувати позу до трансформів (для превʼю).</summary>
            public void Apply(Pose p)
            {
                var abs = Absolute(p);
                foreach (var j in joints) j.localRotation = Local(j, abs);
                body.localPosition = BodyLocalPosition(p);
            }
        }

        // ------------------------------------------------------------------ helpers

        static float S(float t, float hz, float phase = 0f) => Mathf.Sin(2f * Mathf.PI * (hz * t + phase));

        static float Env(float t, float a, float b, float c, float d)
        {
            if (t <= a || t >= d) return 0f;
            if (t < b) return Mathf.SmoothStep(0f, 1f, (t - a) / (b - a));
            if (t <= c) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (t - c) / (d - c));
        }

        // ------------------------------------------------------------------ poses

        public static Pose Evaluate(Rig r, string clip, float t)
        {
            var p = r.RestPose();
            switch (clip)
            {
                case "Idle":
                    p.bodyOffset = r.U * (0.018f * S(t, 0.5f));
                    p.body = r.Q(1.5f * S(t, 0.5f, 0.15f), 4f * S(t, 0.25f, 0.25f), 2.5f * S(t, 0.25f));
                    p.neck = r.Q(5f * S(t, 0.5f, 0.35f), 0f, 4f * S(t, 0.25f, 0.6f));
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? 1f : -1f, ph = i == 0 ? 0f : 0.5f;
                        var up = r.Rot(r.Rot(i == 0 ? r.upRestR : r.upRestL, r.R, -5f + 4f * S(t, 0.5f, ph)), r.F, s * (3f + 2f * S(t, 0.25f, ph)));
                        var fo = r.Rot(i == 0 ? r.foRestR : r.foRestL, r.R, -8f + 5f * S(t, 0.5f, 0.2f + ph));
                        if (i == 0) { p.upR = up; p.foR = fo; p.wristR = 8f * S(t, 0.25f); }
                        else { p.upL = up; p.foL = fo; p.wristL = 8f * S(t, 0.25f, 0.5f); }
                    }
                    break;

                case "Talk":
                {
                    p.bodyOffset = r.U * (0.012f * S(t, 2f));
                    p.body = r.Q(3f * S(t, 1f), 3f * S(t, 0.5f), 2f * S(t, 0.5f, 0.25f));
                    p.neck = r.Q(9f * S(t, 2f, 0.1f), 0f, 5f * S(t, 1f));
                    float g = 0.5f + 0.5f * S(t, 1f), g2 = 0.5f + 0.5f * S(t, 1f, 0.5f);
                    p.upR = r.Side(0.3f + 0.2f * g, -0.45f + 0.15f * g, 0.8f, 1f);
                    p.foR = r.Side(0.8f, 0.2f + 0.35f * S(t, 1f, 0.2f), 0.15f - 0.2f * g, 1f);
                    p.wristR = 20f * S(t, 1f);
                    p.upL = r.Side(0.3f + 0.15f * g2, -0.5f + 0.12f * g2, 0.8f, -1f);
                    p.foL = r.Side(0.8f, 0.15f + 0.3f * S(t, 1f, 0.7f), 0.1f - 0.2f * g2, -1f);
                    p.wristL = 15f * S(t, 1f, 0.5f);
                    break;
                }

                case "Listen":
                {
                    const float f3 = 1f / 3f;
                    p.bodyOffset = r.U * (0.008f * S(t, 2f * f3));
                    p.body = r.Q(8f + 1.5f * S(t, f3), 0f, 10f + 2f * S(t, f3, 0.25f));
                    p.neck = r.Q(-10f + 4f * S(t, 1f), 0f, 6f * S(t, 2f * f3));
                    p.upR = r.Side(0.5f, -0.6f, 0.62f, 1f);
                    p.foR = r.Side(0.5f, 0.6f, -0.55f, 1f);
                    p.upL = r.Side(0.5f, -0.6f, 0.62f, -1f);
                    p.foL = r.Side(0.5f, 0.6f, -0.55f, -1f);
                    p.wristR = 12f + 4f * S(t, f3);
                    p.wristL = -12f - 4f * S(t, f3);
                    break;
                }

                case "Wave":
                {
                    float e = Env(t, 0f, 0.35f, 1.95f, 2.4f);
                    float w = 28f * S(t, 2.5f);
                    p.bodyOffset = r.U * (0.03f * e * Mathf.Abs(S(t, 1.25f)));
                    p.body = r.Q(-3f * e, 6f * e, 6f * e);
                    p.neck = r.Q(6f * S(t, 2.5f) * e, 0f, -8f * e);
                    p.upR = Vector3.Slerp(r.upRestR, r.V(0.15f, 0.82f, 0.55f), e);
                    p.foR = Vector3.Slerp(r.foRestR, r.Rot(r.V(0.2f, 0.98f, 0.05f), r.F, w), e);
                    p.wristR = 15f * S(t, 2.5f, 0.25f) * e;
                    p.upL = Vector3.Slerp(r.upRestL, r.Rot(r.upRestL, r.R, -10f), e);
                    p.foL = Vector3.Slerp(r.foRestL, r.Rot(r.foRestL, r.R, -15f), e);
                    break;
                }

                case "Point":
                {
                    float e = Env(t, 0f, 0.35f, 1.75f, 2.2f);
                    float jab = Env(t, 0.35f, 0.5f, 0.5f, 0.75f);
                    p.body = r.Q(5f * e, 12f * e, -3f * e);
                    p.neck = r.Q(6f * e, 0f, 0f);
                    var target = r.V(0.82f, 0.28f + 0.06f * jab, 0.5f);
                    p.upR = Vector3.Slerp(r.upRestR, target, e);
                    p.foR = Vector3.Slerp(r.foRestR, target, e);
                    p.upL = Vector3.Slerp(r.upRestL, r.Rot(r.upRestL, r.R, 12f), e);
                    p.foL = Vector3.Slerp(r.foRestL, r.Rot(r.foRestL, r.R, 20f), e);
                    break;
                }

                case "Confused":
                {
                    float e = Env(t, 0f, 0.3f, 2.2f, 2.6f);
                    p.bodyOffset = -r.U * (0.015f * e);
                    p.body = r.Q(-4f * e, 0f, 12f * e * S(t, 0.75f));
                    p.neck = r.Q(8f * e, 0f, -14f * e * S(t, 0.75f));
                    p.upR = Vector3.Slerp(r.upRestR, r.V(0.2f, 0.72f, 0.66f), e);
                    p.foR = Vector3.Slerp(r.foRestR, r.Rot(r.V(0.25f, 0.55f, -0.8f), r.U, 14f * S(t, 4f)), e);
                    p.wristR = 20f * S(t, 4f) * e;
                    p.upL = Vector3.Slerp(r.upRestL, r.Side(0.35f, -0.25f, 0.9f, -1f), e);
                    p.foL = Vector3.Slerp(r.foRestL, r.Side(0.75f, 0.45f, 0.48f, -1f), e);
                    p.wristL = -25f * e;
                    break;
                }

                case "Fly":
                {
                    const float hz = 1f / 1.6f;
                    p.bodyOffset = r.U * (0.01f * S(t, 2f * hz));
                    p.body = r.Q(14f + 1.5f * S(t, hz), 0f, 2f * S(t, hz, 0.25f));
                    p.neck = r.Q(-15f + 4f * S(t, 2f * hz), 0f, 3f * S(t, hz));
                    p.upR = r.Rot(r.Side(-0.55f, -0.6f, 0.58f, 1f), r.R, 4f * S(t, 2f * hz));
                    p.foR = r.Side(-0.7f, -0.45f, 0.25f, 1f);
                    p.upL = r.Rot(r.Side(-0.55f, -0.6f, 0.58f, -1f), r.R, 4f * S(t, 2f * hz, 0.5f));
                    p.foL = r.Side(-0.7f, -0.45f, 0.25f, -1f);
                    p.wristR = 6f * S(t, 2f * hz);
                    p.wristL = -6f * S(t, 2f * hz);
                    break;
                }
            }
            return p;
        }

        public static float Length(string clip)
        {
            switch (clip)
            {
                case "Idle": return 4f;
                case "Talk": return 2f;
                case "Listen": return 3f;
                case "Wave": return 2.4f;
                case "Point": return 2.2f;
                case "Confused": return 2.6f;
                case "Fly": return 1.6f;
                default: return 1f;
            }
        }

        public static bool Loops(string clip) => clip == "Idle" || clip == "Talk" || clip == "Listen" || clip == "Fly";

        // ------------------------------------------------------------------ build

        public static AnimatorController Build(GameObject robotModel)
        {
            System.IO.Directory.CreateDirectory(Dir);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(robotModel);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;
            var clips = new Dictionary<string, AnimationClip>();
            try
            {
                var rig = new Rig(inst.transform);
                foreach (var name in ClipNames)
                    clips[name] = MakeClip(rig, name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
            var controller = BuildController(clips);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static AnimationClip MakeClip(Rig rig, string name)
        {
            string path = $"{Dir}/Guide_{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip) clip.ClearCurves();
            else
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.name = "Guide_" + name;
            clip.frameRate = Fps;

            float length = Length(name);
            int frames = Mathf.RoundToInt(length * Fps);
            var joints = rig.joints;
            var rot = new AnimationCurve[joints.Length, 4];
            for (int i = 0; i < joints.Length; i++)
                for (int c = 0; c < 4; c++) rot[i, c] = new AnimationCurve();
            var pos = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var prev = new Quaternion[joints.Length];

            for (int f = 0; f <= frames; f++)
            {
                float t = Mathf.Min(length, f / Fps);
                var pose = Evaluate(rig, name, t);
                var abs = rig.Absolute(pose);
                for (int i = 0; i < joints.Length; i++)
                {
                    var q = rig.Local(joints[i], abs);
                    if (f > 0 && Quaternion.Dot(q, prev[i]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev[i] = q;
                    rot[i, 0].AddKey(t, q.x);
                    rot[i, 1].AddKey(t, q.y);
                    rot[i, 2].AddKey(t, q.z);
                    rot[i, 3].AddKey(t, q.w);
                }
                var bp = rig.BodyLocalPosition(pose);
                pos[0].AddKey(t, bp.x);
                pos[1].AddKey(t, bp.y);
                pos[2].AddKey(t, bp.z);
            }

            string[] comp = { "x", "y", "z", "w" };
            for (int i = 0; i < joints.Length; i++)
            {
                string p = AnimationUtility.CalculateTransformPath(joints[i], rig.root);
                for (int c = 0; c < 4; c++)
                {
                    Smooth(rot[i, c]);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(p, typeof(Transform), "m_LocalRotation." + comp[c]), rot[i, c]);
                }
            }
            string bodyPath = AnimationUtility.CalculateTransformPath(rig.body, rig.root);
            for (int c = 0; c < 3; c++)
            {
                Smooth(pos[c]);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(bodyPath, typeof(Transform), "m_LocalPosition." + comp[c]), pos[c]);
            }
            clip.EnsureQuaternionContinuity();

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = Loops(name);
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static void Smooth(AnimationCurve c)
        {
            for (int k = 0; k < c.length; k++) c.SmoothTangents(k, 0f);
        }

        static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Talking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Listening", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Flying", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Point", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Confused", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState AddState(string n, Vector2 pos)
            {
                var st = sm.AddState(n, pos);
                st.motion = clips[n];
                st.writeDefaultValues = true;
                return st;
            }

            var idle = AddState("Idle", new Vector2(300, 100));
            var talk = AddState("Talk", new Vector2(600, 0));
            var listen = AddState("Listen", new Vector2(600, 200));
            var fly = AddState("Fly", new Vector2(300, 320));
            var wave = AddState("Wave", new Vector2(0, 0));
            var point = AddState("Point", new Vector2(0, 120));
            var confused = AddState("Confused", new Vector2(0, 240));
            sm.defaultState = idle;

            void Cond(AnimatorState from, AnimatorState to, string param, bool value, float duration = 0.25f)
            {
                var tr = from.AddTransition(to);
                tr.hasExitTime = false;
                tr.duration = duration;
                tr.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
            }

            Cond(idle, talk, "Talking", true);
            Cond(talk, idle, "Talking", false);
            Cond(listen, idle, "Listening", false);
            Cond(listen, talk, "Talking", true);
            Cond(fly, idle, "Flying", false, 0.35f);

            // слухання голосового запиту має найвищий пріоритет і перериває будь-яку дію
            var anyListen = sm.AddAnyStateTransition(listen);
            anyListen.hasExitTime = false;
            anyListen.duration = 0.25f;
            anyListen.canTransitionToSelf = false;
            anyListen.AddCondition(AnimatorConditionMode.If, 0f, "Listening");

            var anyFly = sm.AddAnyStateTransition(fly);
            anyFly.hasExitTime = false;
            anyFly.duration = 0.35f;
            anyFly.canTransitionToSelf = false;
            anyFly.AddCondition(AnimatorConditionMode.If, 0f, "Flying");

            foreach (var (state, trigger) in new[] { (wave, "Wave"), (point, "Point"), (confused, "Confused") })
            {
                var any = sm.AddAnyStateTransition(state);
                any.hasExitTime = false;
                any.duration = 0.2f;
                any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.If, 0f, trigger);

                var back = state.AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.25f;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }
    }
}
