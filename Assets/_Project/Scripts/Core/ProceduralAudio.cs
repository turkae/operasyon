using System;
using UnityEngine;

namespace Joak.Core
{
    /// <summary>Ses dosyası bağlanmadığında kullanılan sentez sesleri.</summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 32000;
        private const float Tau = Mathf.PI * 2f;

        public static AudioClip Create(Sfx id)
        {
            switch (id)
            {
                case Sfx.BattleRifleShot: return Gunshot("g3", 1.1f, 9f, 0.45f, 85f, 1f, 0f);
                case Sfx.AssaultRifleShot: return Gunshot("ak", 0.9f, 13f, 0.65f, 110f, 0.8f, 0.35f);
                case Sfx.PistolShot: return Gunshot("pistol", 0.55f, 20f, 0.7f, 160f, 0.45f, 0.1f);
                case Sfx.SuppressedShot: return Gunshot("suppressed", 0.2f, 32f, 0.14f, 140f, 0.2f, 0.12f);
                case Sfx.SniperShot: return Gunshot("sniper", 1.7f, 6f, 0.55f, 65f, 1f, 0f);
                case Sfx.Explosion: return Gunshot("explosion", 2.2f, 2.6f, 0.12f, 45f, 1f, 0f);
                case Sfx.ShellDrop: return ShellDrop();
                case Sfx.DryFire: return Clicks("dryfire", 0.12f, new[] { 0f }, 2400f);
                case Sfx.Reload: return Clicks("reload", 0.9f, new[] { 0.02f, 0.38f, 0.72f }, 1500f);
                case Sfx.ImpactMetal: return Ping("metal", 0.3f, 2900f, 4100f, 16f, 0.25f);
                case Sfx.ImpactGlass: return Ping("glass", 0.45f, 5200f, 6900f, 11f, 0.5f);
                case Sfx.ImpactDirt: return Gunshot("dirt", 0.18f, 36f, 0.2f, 120f, 0f, 0f);
                case Sfx.RadioOpen: return Radio("radio_open", false);
                case Sfx.RadioClose: return Radio("radio_close", true);
                case Sfx.UiClick: return Clicks("ui", 0.06f, new[] { 0f }, 1800f);
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        public static AudioClip Create(LoopSound id)
        {
            switch (id)
            {
                case LoopSound.ArmoredEngine: return Engine();
                case LoopSound.Siren: return Siren();
                case LoopSound.HelicopterRotor: return Rotor();
                case LoopSound.ForestWind: return Wind();
                case LoopSound.DistantFirefight: return Firefight();
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        private static float Noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

        private static AudioClip Build(string name, float[] data)
        {
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float gain = 0.9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= gain;

            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Gunshot(string name, float seconds, float decay, float brightness,
            float thumpHz, float echo, float metallic)
        {
            var random = new System.Random(name.Length * 7919);
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float filtered = 0f, phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                filtered += (Noise(random) - filtered) * brightness;
                phase += Tau * thumpHz * Mathf.Exp(-t * 6f) / SampleRate;
                float body = filtered * Mathf.Exp(-t * decay);
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * decay * 1.4f) * 0.8f;
                float ring = Mathf.Sin(Tau * 2350f * t) * Mathf.Exp(-t * 38f) * metallic;
                data[i] = (body + thump + ring) * Mathf.Min(1f, t * 2000f);
            }

            if (echo > 0f)
            {
                // Vadi yankısı: kuru sinyalden gecikmeli, alçak geçiren kopyalar.
                var dry = (float[])data.Clone();
                float[] delays = { 0.13f, 0.29f, 0.47f };
                float[] gains = { 0.28f, 0.17f, 0.09f };
                for (int tap = 0; tap < delays.Length; tap++)
                {
                    int offset = (int)(delays[tap] * SampleRate);
                    float soft = 0f;
                    for (int i = offset; i < count; i++)
                    {
                        soft += (dry[i - offset] - soft) * 0.25f;
                        data[i] += soft * gains[tap] * echo;
                    }
                }
            }

            FadeOut(data, 0.03f);
            return Build(name, data);
        }

        private static void FadeOut(float[] data, float seconds)
        {
            int fade = Mathf.Min(data.Length, (int)(seconds * SampleRate));
            for (int i = 0; i < fade; i++) data[data.Length - 1 - i] *= i / (float)fade;
        }

        private static AudioClip ShellDrop()
        {
            var data = new float[(int)(0.6f * SampleRate)];
            float[] hits = { 0f, 0.16f, 0.27f, 0.34f };
            for (int h = 0; h < hits.Length; h++)
            {
                int start = (int)(hits[h] * SampleRate);
                float gain = 1f / (1f + h * 1.4f);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    data[i] += (Mathf.Sin(Tau * 4300f * t) + 0.6f * Mathf.Sin(Tau * 6700f * t)) * Mathf.Exp(-t * 45f) * gain;
                }
            }

            return Build("shell", data);
        }

        private static AudioClip Clicks(string name, float seconds, float[] times, float tone)
        {
            var random = new System.Random(11);
            var data = new float[(int)(seconds * SampleRate)];
            foreach (float time in times)
            {
                int start = (int)(time * SampleRate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    if (t > 0.06f) break;
                    data[i] += (Noise(random) * 0.6f + Mathf.Sin(Tau * tone * t)) * Mathf.Exp(-t * 120f);
                }
            }

            return Build(name, data);
        }

        private static AudioClip Ping(string name, float seconds, float a, float b, float decay, float grit)
        {
            var random = new System.Random(23);
            var data = new float[(int)(seconds * SampleRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = (Mathf.Sin(Tau * a * t) + Mathf.Sin(Tau * b * t) * 0.5f) * Mathf.Exp(-t * decay)
                          + Noise(random) * grit * Mathf.Exp(-t * decay * 2.5f);
            }

            FadeOut(data, 0.02f);
            return Build(name, data);
        }

        private static AudioClip Radio(string name, bool closing)
        {
            var random = new System.Random(closing ? 31 : 29);
            var data = new float[(int)(0.18f * SampleRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                bool beeping = closing ? t > 0.1f : t > 0.03f && t < 0.11f;
                float beep = beeping ? Mathf.Sin(Tau * (closing ? 950f : 1350f) * t) * 0.6f : 0f;
                bool hiss = closing ? t < 0.09f : t < 0.025f;
                data[i] = beep + (hiss ? Noise(random) * 0.45f : 0f);
            }

            FadeOut(data, 0.01f);
            return Build(name, data);
        }

        /// <summary>Kuyruğu başa harmanlayarak dikişsiz döngü üretir.</summary>
        private static float[] Loopable(float[] source, int length)
        {
            var result = new float[length];
            Array.Copy(source, result, length);
            int fade = source.Length - length;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                result[i] = source[i] * k + source[length + i] * (1f - k);
            }

            return result;
        }

        private static AudioClip Engine()
        {
            var random = new System.Random(41);
            int length = SampleRate * 2;
            var data = new float[length + SampleRate / 8];
            float rumble = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                rumble += (Noise(random) - rumble) * 0.06f;
                float firing = Mathf.Sin(Tau * 38f * t) + 0.55f * Mathf.Sin(Tau * 76f * t) + 0.3f * Mathf.Sin(Tau * 114f * t);
                float lope = 0.82f + 0.18f * Mathf.Sin(Tau * 9.5f * t);
                data[i] = firing * lope * 0.6f + rumble * 1.4f;
            }

            return Build("engine", Loopable(data, length));
        }

        private static AudioClip Siren()
        {
            // 3 sn periyot, ortalama 1000 Hz: döngü sonunda faz tam sayıda çevrim tamamlar.
            var data = new float[SampleRate * 3];
            double phase = 0.0;
            for (int i = 0; i < data.Length; i++)
            {
                double t = i / (double)SampleRate;
                double frequency = 1000.0 - 380.0 * Math.Cos(2.0 * Math.PI * t / 3.0);
                phase += 2.0 * Math.PI * frequency / SampleRate;
                data[i] = (float)(Math.Sin(phase) + 0.35 * Math.Sin(phase * 2.0) + 0.15 * Math.Sin(phase * 3.0));
            }

            return Build("siren", data);
        }

        private static AudioClip Rotor()
        {
            var random = new System.Random(43);
            int length = SampleRate * 2;
            var data = new float[length + SampleRate / 8];
            float air = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                air += (Noise(random) - air) * 0.12f;
                float blade = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Tau * 11f * t)), 4f);
                data[i] = air * (0.35f + blade * 1.6f) + Mathf.Sin(Tau * 55f * t) * blade + Mathf.Sin(Tau * 410f * t) * 0.05f;
            }

            return Build("rotor", Loopable(data, length));
        }

        private static AudioClip Wind()
        {
            var random = new System.Random(47);
            int length = SampleRate * 6;
            var data = new float[length + SampleRate];
            float low = 0f, high = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                low += (Noise(random) - low) * 0.02f;
                high += (Noise(random) - high) * 0.18f;
                float gust = 0.65f + 0.35f * Mathf.Sin(Tau * t / 6f) * Mathf.Sin(Tau * t / 2f);
                data[i] = (low * 2.2f + high * 0.18f) * gust;
            }

            return Build("wind", Loopable(data, length));
        }

        private static AudioClip Firefight()
        {
            var random = new System.Random(53);
            var data = new float[SampleRate * 8];
            for (int burst = 0; burst < 14; burst++)
            {
                int start = random.Next(0, data.Length - SampleRate);
                int shots = random.Next(1, 6);
                for (int s = 0; s < shots; s++)
                {
                    int offset = start + s * (SampleRate / 9);
                    float soft = 0f;
                    for (int i = 0; i < SampleRate / 3 && offset + i < data.Length; i++)
                    {
                        float t = i / (float)SampleRate;
                        soft += (Noise(random) - soft) * 0.08f;
                        data[offset + i] += soft * Mathf.Exp(-t * 14f);
                    }
                }
            }

            FadeOut(data, 0.1f);
            return Build("firefight", data);
        }
    }
}
