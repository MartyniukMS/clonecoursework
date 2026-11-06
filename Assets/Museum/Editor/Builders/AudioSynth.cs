using System;
using System.IO;
using UnityEngine;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Простий синтезатор для генерації звуків зворотного зв'язку та «голосу» робота-гіда (WAV, 44.1 кГц, моно).
    /// </summary>
    public static class AudioSynth
    {
        const int Rate = 44100;

        static void WriteWav(string path, float[] samples)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            float peak = 0f;
            foreach (var s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
            float norm = peak > 0.98f ? 0.98f / peak : 1f;
            using (var fs = new FileStream(path, FileMode.Create))
            using (var bw = new BinaryWriter(fs))
            {
                int dataLen = samples.Length * 2;
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataLen);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(Rate);
                bw.Write(Rate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataLen);
                foreach (var s in samples)
                    bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * norm * 32767f), -32768, 32767));
            }
        }

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        /// <summary>Тон зі зміною частоти та експоненційним загасанням; додається в буфер.</summary>
        static void Tone(float[] buf, float start, float dur, float f0, float f1, float amp,
            float attack = 0.005f, float decay = 6f, float harmonics = 0f, float vibratoHz = 0f, float vibratoDepth = 0f)
        {
            int s0 = Mathf.FloorToInt(start * Rate);
            int n = Mathf.FloorToInt(dur * Rate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float k = t / dur;
                float f = Mathf.Lerp(f0, f1, k);
                if (vibratoHz > 0f) f *= 1f + vibratoDepth * Mathf.Sin(2f * Mathf.PI * vibratoHz * t);
                phase += 2.0 * Math.PI * f / Rate;
                float env = Mathf.Clamp01(t / attack) * Mathf.Exp(-decay * t) * Mathf.Clamp01((dur - t) / 0.01f);
                float v = Mathf.Sin((float)phase);
                if (harmonics > 0f)
                    v += harmonics * (0.33f * Mathf.Sin((float)phase * 3f) + 0.15f * Mathf.Sin((float)phase * 5f));
                buf[s0 + i] += v * env * amp;
            }
        }

        static void Bell(float[] buf, float start, float f, float amp, float decay = 5f)
        {
            float dur = Mathf.Min(buf.Length / (float)Rate - start, 1.5f);
            Tone(buf, start, dur, f, f, amp, 0.002f, decay);
            Tone(buf, start, dur, f * 2.76f, f * 2.76f, amp * 0.35f, 0.002f, decay * 1.8f);
            Tone(buf, start, dur, f * 5.4f, f * 5.4f, amp * 0.12f, 0.002f, decay * 3f);
        }

        static void Noise(float[] buf, float start, float dur, float amp, float lowpass, int seed, float fadeIn = 0.05f)
        {
            var rnd = new System.Random(seed);
            int s0 = Mathf.FloorToInt(start * Rate);
            int n = Mathf.FloorToInt(dur * Rate);
            float y = 0f;
            float a = Mathf.Clamp01(lowpass);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rnd.NextDouble() * 2 - 1);
                y += a * (x - y);
                float env = Mathf.Clamp01(t / fadeIn) * Mathf.Clamp01((dur - t) / (dur * 0.6f));
                buf[s0 + i] += y * env * amp;
            }
        }

        public static void GenerateAll(string dir)
        {
            // --- UI / exhibits
            var hover = Buffer(0.09f);
            Tone(hover, 0f, 0.09f, 1250f, 1550f, 0.35f, 0.004f, 30f);
            WriteWav(Path.Combine(dir, "ui_hover.wav"), hover);

            var select = Buffer(0.9f);
            Bell(select, 0f, 1318.5f, 0.45f, 4f);
            Bell(select, 0.07f, 1975.5f, 0.35f, 4.5f);
            WriteWav(Path.Combine(dir, "ui_select.wav"), select);

            var open = Buffer(0.45f);
            Tone(open, 0f, 0.4f, 520f, 640f, 0.22f, 0.03f, 5f);
            Tone(open, 0.03f, 0.38f, 780f, 960f, 0.18f, 0.03f, 5f);
            Tone(open, 0.06f, 0.36f, 1040f, 1280f, 0.14f, 0.03f, 6f);
            Noise(open, 0f, 0.35f, 0.08f, 0.15f, 3, 0.12f);
            WriteWav(Path.Combine(dir, "ui_panel_open.wav"), open);

            var close = Buffer(0.38f);
            Tone(close, 0f, 0.34f, 1100f, 760f, 0.16f, 0.01f, 7f);
            Tone(close, 0.04f, 0.32f, 740f, 520f, 0.2f, 0.01f, 7f);
            Noise(close, 0f, 0.25f, 0.06f, 0.12f, 5, 0.02f);
            WriteWav(Path.Combine(dir, "ui_panel_close.wav"), close);

            var button = Buffer(0.08f);
            Tone(button, 0f, 0.07f, 1900f, 1700f, 0.35f, 0.001f, 45f);
            Noise(button, 0f, 0.012f, 0.25f, 0.6f, 9, 0.001f);
            WriteWav(Path.Combine(dir, "ui_button.wav"), button);

            var home = Buffer(0.45f);
            Tone(home, 0f, 0.4f, 380f, 720f, 0.3f, 0.02f, 4f, 0.2f);
            WriteWav(Path.Combine(dir, "ui_return.wav"), home);

            // --- robot voice
            for (int k = 0; k < 4; k++)
            {
                var rnd = new System.Random(100 + k);
                var chirp = Buffer(0.75f);
                float t = 0f;
                int count = 3 + rnd.Next(3);
                for (int i = 0; i < count && t < 0.65f; i++)
                {
                    float d = 0.05f + (float)rnd.NextDouble() * 0.07f;
                    float f0 = 650f + (float)rnd.NextDouble() * 1100f;
                    float f1 = f0 * (0.75f + (float)rnd.NextDouble() * 0.6f);
                    Tone(chirp, t, d, f0, f1, 0.3f, 0.004f, 8f, 0.35f, 28f, 0.04f);
                    t += d + 0.015f + (float)rnd.NextDouble() * 0.03f;
                }
                WriteWav(Path.Combine(dir, $"robot_chirp_{k + 1}.wav"), chirp);
            }

            var greet = Buffer(1.0f);
            float[] notes = { 1046.5f, 1318.5f, 1568f, 2093f };
            for (int i = 0; i < notes.Length; i++)
                Tone(greet, i * 0.09f, 0.12f, notes[i], notes[i] * 1.03f, 0.3f, 0.004f, 6f, 0.3f);
            Tone(greet, 0.4f, 0.4f, 2093f, 2093f, 0.18f, 0.01f, 5f, 0.2f, 16f, 0.03f);
            WriteWav(Path.Combine(dir, "robot_greet.wav"), greet);

            var confused = Buffer(1.0f);
            Tone(confused, 0f, 0.35f, 900f, 430f, 0.32f, 0.01f, 2f, 0.3f, 7f, 0.03f);
            Tone(confused, 0.42f, 0.4f, 430f, 820f, 0.3f, 0.01f, 2f, 0.3f, 9f, 0.04f);
            WriteWav(Path.Combine(dir, "robot_confused.wav"), confused);

            var listen = Buffer(0.4f);
            Tone(listen, 0f, 0.1f, 800f, 1000f, 0.3f, 0.004f, 8f, 0.2f);
            Tone(listen, 0.13f, 0.14f, 1200f, 1550f, 0.3f, 0.004f, 8f, 0.2f);
            WriteWav(Path.Combine(dir, "robot_listen.wav"), listen);

            var point = Buffer(0.45f);
            Tone(point, 0f, 0.1f, 1400f, 1450f, 0.3f, 0.003f, 10f, 0.25f);
            Tone(point, 0.12f, 0.25f, 1850f, 1900f, 0.26f, 0.003f, 6f, 0.25f);
            WriteWav(Path.Combine(dir, "robot_point.wav"), point);

            // безшовна петля гудіння антигравітаційного двигуна (2 c)
            var hum = Buffer(2f);
            for (int i = 0; i < hum.Length; i++)
            {
                float t = i / (float)Rate;
                float trem = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                hum[i] = trem * (0.22f * Mathf.Sin(2f * Mathf.PI * 110f * t) +
                                 0.1f * Mathf.Sin(2f * Mathf.PI * 220f * t) +
                                 0.04f * Mathf.Sin(2f * Mathf.PI * 330f * t));
            }
            WriteWav(Path.Combine(dir, "robot_hum_loop.wav"), hum);
        }
    }
}
