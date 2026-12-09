using System;
using UnityEngine;

namespace ArmyGrowth
{
    public enum Sfx
    {
        Rifle, Shotgun, MachineGun, Rocket, Laser,
        Hit, Explosion, BigExplosion, EnemyDie, SoldierDie,
        GateGood, GateBad, PowerUp, Recruit, Coin, Click,
        BossRoar, Slam, Warning, Victory, Defeat, Shield, Star
    }

    public enum MusicTrack { Menu, Battle }

    /// <summary>
    /// Procedural sound design: every effect and both music loops are synthesised from oscillators,
    /// filtered noise and envelopes at startup. Pure C# (float arrays) so it is unit tested and can be
    /// exported to WAV; AudioManager turns the samples into AudioClips.
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 22050;
        const float Tau = Mathf.PI * 2f;

        public static int Count => Enum.GetValues(typeof(Sfx)).Length;

        public static float[] Generate(Sfx s)
        {
            var rng = new System.Random(1000 + (int)s);
            float[] d;
            switch (s)
            {
                case Sfx.Rifle: d = Gunshot(rng, 0.13f, 2600f, 40f, 130f, 0.55f); break;
                case Sfx.Shotgun: d = Gunshot(rng, 0.26f, 1800f, 16f, 90f, 0.8f); break;
                case Sfx.MachineGun: d = Gunshot(rng, 0.075f, 3200f, 65f, 180f, 0.4f); break;
                case Sfx.Rocket: d = Rocket(rng); break;
                case Sfx.Laser: d = Laser(); break;
                case Sfx.Hit: d = Hit(rng); break;
                case Sfx.Explosion: d = Boom(rng, 0.7f, 1200f, 6f, 60f); break;
                case Sfx.BigExplosion: d = Boom(rng, 1.25f, 900f, 3.5f, 45f); break;
                case Sfx.EnemyDie: d = Pop(rng, 0.16f, 620f, 150f, 26f); break;
                case Sfx.SoldierDie: d = Pop(rng, 0.13f, 320f, 110f, 30f); break;
                case Sfx.GateGood: d = Arpeggio(new[] { 523.25f, 659.25f, 783.99f }, 0.09f, 0.18f, Wave.Triangle); break;
                case Sfx.GateBad: d = Arpeggio(new[] { 392f, 311.13f, 261.63f }, 0.1f, 0.15f, Wave.Square, 0.35f); break;
                case Sfx.PowerUp: d = PowerUp(); break;
                case Sfx.Recruit: d = Arpeggio(new[] { 783.99f, 1046.5f }, 0.08f, 0.2f, Wave.Triangle); break;
                case Sfx.Coin: d = Arpeggio(new[] { 987.77f, 1318.5f }, 0.06f, 0.14f, Wave.Square, 0.3f); break;
                case Sfx.Click: d = Tone(0.045f, 900f, 0f, 90f, Wave.Sine); break;
                case Sfx.BossRoar: d = Roar(rng); break;
                case Sfx.Slam: d = Boom(rng, 0.6f, 500f, 7f, 80f); break;
                case Sfx.Warning: d = Beeps(); break;
                case Sfx.Victory: d = Fanfare(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, true); break;
                case Sfx.Defeat: d = Fanfare(new[] { 392f, 329.63f, 261.63f, 196f }, false); break;
                case Sfx.Shield: d = Ping(1400f, 2100f, 0.16f); break;
                case Sfx.Star: d = Ping(1567.98f, 2093f, 0.28f); break;
                default: d = new float[256]; break;
            }
            Normalize(d, 0.9f);
            return d;
        }

        // ------------------------------------------------------------------ building blocks

        enum Wave { Sine, Triangle, Square, Saw }

        static float Osc(Wave w, float phase)
        {
            float p = phase - Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Triangle: return 4f * Mathf.Abs(p - 0.5f) - 1f;
                case Wave.Square: return p < 0.5f ? 0.8f : -0.8f;
                case Wave.Saw: return 2f * p - 1f;
                default: return Mathf.Sin(p * Tau);
            }
        }

        static float[] Buffer(float seconds) => new float[Mathf.Max(64, Mathf.RoundToInt(seconds * SampleRate))];
        static float Noise(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        static float Lp(float cutoff) => 1f - Mathf.Exp(-Tau * Mathf.Max(20f, cutoff) / SampleRate);

        static void Normalize(float[] d, float peak, bool fades = true)
        {
            float max = 0f;
            foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
            if (max < 1e-5f) return;
            float k = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
            if (!fades) return;
            // 3 ms fade in / 8 ms fade out: no clicks at clip boundaries.
            int fi = Mathf.Min(d.Length / 4, SampleRate * 3 / 1000), fo = Mathf.Min(d.Length / 4, SampleRate * 8 / 1000);
            for (int i = 0; i < fi; i++) d[i] *= i / (float)fi;
            for (int i = 0; i < fo; i++) d[d.Length - 1 - i] *= i / (float)fo;
        }

        // ------------------------------------------------------------------ recipes

        /// <summary>Filtered noise crack plus a pitched-down body thump.</summary>
        static float[] Gunshot(System.Random rng, float len, float cutoff, float decay, float thump, float body)
        {
            var d = Buffer(len);
            float lp = 0f, ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * decay);
                lp += (Noise(rng) - lp) * Lp(cutoff * (0.35f + env * 0.65f));
                float f = thump * (1f + 1.5f * Mathf.Exp(-t * 60f));
                ph += f / SampleRate;
                d[i] = lp * env * 1.4f + Mathf.Sin(ph * Tau) * Mathf.Exp(-t * decay * 0.7f) * body;
            }
            return d;
        }

        static float[] Rocket(System.Random rng)
        {
            var d = Buffer(0.5f);
            float lp = 0f, ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate, k = t / 0.5f;
                float env = Mathf.Min(1f, t / 0.04f) * (1f - k) * (1f - k);
                lp += (Noise(rng) - lp) * Lp(Mathf.Lerp(500f, 2600f, k));
                ph += Mathf.Lerp(70f, 140f, k) / SampleRate;
                d[i] = (lp * 0.9f + Mathf.Sin(ph * Tau) * 0.5f) * env;
            }
            return d;
        }

        static float[] Laser()
        {
            var d = Buffer(0.22f);
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate, k = t / 0.22f;
                float f = Mathf.Lerp(1900f, 380f, Mathf.Sqrt(k)) * (1f + 0.03f * Mathf.Sin(t * Tau * 40f));
                ph += f / SampleRate;
                d[i] = (Mathf.Sin(ph * Tau) * 0.8f + Osc(Wave.Square, ph * 0.5f) * 0.2f) * Mathf.Exp(-t * 12f);
            }
            return d;
        }

        static float[] Hit(System.Random rng)
        {
            var d = Buffer(0.06f);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                lp += (Noise(rng) - lp) * Lp(5000f);
                d[i] = (lp + Mathf.Sin(t * Tau * 1800f) * 0.3f) * Mathf.Exp(-t * 80f);
            }
            return d;
        }

        /// <summary>Explosion: rumbling low-passed noise sweeping down, plus a sub-bass drop.</summary>
        static float[] Boom(System.Random rng, float len, float cutoff, float decay, float sub)
        {
            var d = Buffer(len);
            float lp = 0f, lp2 = 0f, ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * decay);
                float c = Mathf.Lerp(cutoff, 140f, Mathf.Clamp01(t / len));
                lp += (Noise(rng) - lp) * Lp(c);
                lp2 += (lp - lp2) * Lp(c * 1.5f);
                ph += sub * (1f + Mathf.Exp(-t * 10f)) / SampleRate;
                d[i] = lp2 * env * 2.2f + Mathf.Sin(ph * Tau) * env * 0.8f;
            }
            return d;
        }

        static float[] Pop(System.Random rng, float len, float from, float to, float decay)
        {
            var d = Buffer(len);
            float ph = 0f, lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                ph += Mathf.Lerp(from, to, Mathf.Clamp01(t / len)) / SampleRate;
                lp += (Noise(rng) - lp) * Lp(2500f);
                d[i] = (Mathf.Sin(ph * Tau) + lp * 0.35f) * Mathf.Exp(-t * decay);
            }
            return d;
        }

        static float[] Tone(float len, float freq, float sweepTo, float decay, Wave w)
        {
            var d = Buffer(len);
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = sweepTo > 0f ? Mathf.Lerp(freq, sweepTo, t / len) : freq;
                ph += f / SampleRate;
                d[i] = Osc(w, ph) * Mathf.Exp(-t * decay);
            }
            return d;
        }

        /// <summary>Notes played one after another, each ringing out with a soft octave shimmer.</summary>
        static float[] Arpeggio(float[] notes, float step, float ring, Wave w, float level = 1f)
        {
            var d = Buffer(step * (notes.Length - 1) + ring + 0.05f);
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * step * SampleRate);
                float ph = 0f;
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    ph += notes[n] / SampleRate;
                    float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * (6f / ring));
                    d[i] += (Osc(w, ph) * level + Mathf.Sin(ph * 2f * Tau) * 0.25f) * env;
                }
            }
            return d;
        }

        static float[] PowerUp()
        {
            var d = Buffer(0.55f);
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate, k = t / 0.55f;
                float f = Mathf.Lerp(380f, 1650f, k * k);
                ph += f / SampleRate;
                float trem = 0.75f + 0.25f * Mathf.Sin(t * Tau * 18f);
                d[i] = (Osc(Wave.Triangle, ph) + Mathf.Sin(ph * 2f * Tau) * 0.3f) * trem * Mathf.Min(1f, t / 0.02f) * (1f - k);
            }
            return d;
        }

        static float[] Roar(System.Random rng)
        {
            var d = Buffer(1.25f);
            float ph = 0f, lp = 0f, nlp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate, k = t / 1.25f;
                float f = 72f * (1f + 0.08f * Mathf.Sin(t * Tau * 7f)) * (1f - 0.25f * k);
                ph += f / SampleRate;
                nlp += (Noise(rng) - nlp) * Lp(700f);
                float raw = Osc(Wave.Saw, ph) * 0.8f + Osc(Wave.Saw, ph * 1.505f) * 0.4f + nlp * 0.6f;
                lp += (raw - lp) * Lp(Mathf.Lerp(1400f, 500f, k));
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.25f)) * Mathf.Pow(1f - k, 0.7f);
                d[i] = lp * env;
            }
            return d;
        }

        static float[] Beeps()
        {
            var d = Buffer(0.42f);
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                ph += 880f / SampleRate;
                bool on = t < 0.14f || (t > 0.2f && t < 0.34f);
                d[i] = on ? Osc(Wave.Square, ph) * 0.6f : 0f;
            }
            // Soften the square-wave edges.
            float lp = 0f, a = Lp(3500f);
            for (int i = 0; i < d.Length; i++) { lp += (d[i] - lp) * a; d[i] = lp; }
            return d;
        }

        static float[] Ping(float f1, float f2, float len)
        {
            var d = Buffer(len);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                d[i] = (Mathf.Sin(t * Tau * f1) + Mathf.Sin(t * Tau * f2) * 0.6f) * Mathf.Exp(-t * (8f / len)) * Mathf.Min(1f, t / 0.003f);
            }
            return d;
        }

        /// <summary>Victory: rising notes then a held major chord. Defeat: slow falling notes.</summary>
        static float[] Fanfare(float[] notes, bool victory)
        {
            float step = victory ? 0.12f : 0.26f;
            float tail = victory ? 0.9f : 0.6f;
            var d = Buffer(step * notes.Length + tail);
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * step * SampleRate);
                bool last = n == notes.Length - 1;
                float ring = last ? tail + step : step * 1.6f;
                float ph = 0f;
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    if (t > ring) break;
                    ph += notes[n] / SampleRate;
                    float env = Mathf.Min(1f, t / 0.01f) * (1f - t / ring);
                    d[i] += (Osc(Wave.Triangle, ph) + Osc(Wave.Square, ph) * 0.15f) * env;
                    if (victory && last)
                    {
                        d[i] += Osc(Wave.Triangle, t * notes[0] * 1.0f) * env * 0.5f;
                        d[i] += Osc(Wave.Triangle, t * notes[2] * 1.0f) * env * 0.5f;
                    }
                }
            }
            return d;
        }

        // ------------------------------------------------------------------ music

        /// <summary>
        /// A seamless 8-bar loop: kick/snare/hat drums, a bass line and a soft chord pad over
        /// I–vi–IV–V. Battle is 128 BPM and punchy; Menu is 96 BPM, softer, without the snare.
        /// </summary>
        public static float[] Music(MusicTrack track)
        {
            bool battle = track == MusicTrack.Battle;
            float bpm = battle ? 128f : 96f;
            float beat = 60f / bpm;
            int bars = 8;
            var d = Buffer(bars * 4 * beat);
            int samplesPerBeat = Mathf.RoundToInt(beat * SampleRate);
            var rng = new System.Random(battle ? 77 : 33);

            // Chord roots (Hz) for C–Am–F–G, two bars each.
            float[] roots = { 130.81f, 110f, 87.31f, 98f };
            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392f }, new[] { 220f, 261.63f, 329.63f },
                new[] { 174.61f, 220f, 261.63f }, new[] { 196f, 246.94f, 293.66f }
            };

            for (int b = 0; b < bars * 4; b++)
            {
                int start = b * samplesPerBeat;
                int chord = (b / 8) % 4;
                // Kick on every beat (battle) or on 1 and 3 (menu).
                if (battle || b % 2 == 0) AddKick(d, start);
                if (battle && b % 2 == 1) AddSnare(d, start, rng);
                // Hats on off-beats.
                AddHat(d, start + samplesPerBeat / 2, rng, battle ? 0.22f : 0.12f);
                if (battle) AddHat(d, start + samplesPerBeat / 4 * 3, rng, 0.1f);
                // Bass: root on the beat, octave on the off-beat.
                AddBass(d, start, samplesPerBeat / 2, roots[chord], battle ? 0.45f : 0.32f);
                AddBass(d, start + samplesPerBeat / 2, samplesPerBeat / 2, roots[chord] * (battle ? 2f : 1.5f), battle ? 0.3f : 0.22f);
                // Pad once per bar.
                if (b % 4 == 0) AddPad(d, start, samplesPerBeat * 4, chords[chord], battle ? 0.12f : 0.18f);
            }
            Normalize(d, 0.8f, false); // no fades: the loop point must be seamless
            return d;
        }

        static void AddKick(float[] d, int start)
        {
            float ph = 0f;
            int len = SampleRate / 4;
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                ph += (50f + 110f * Mathf.Exp(-t * 35f)) / SampleRate;
                d[start + i] += Mathf.Sin(ph * Tau) * Mathf.Exp(-t * 14f) * 0.9f;
            }
        }

        static void AddSnare(float[] d, int start, System.Random rng)
        {
            int len = SampleRate / 6;
            float lp = 0f;
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                lp += (Noise(rng) - lp) * Lp(4500f);
                d[start + i] += (lp * 0.7f + Mathf.Sin(t * Tau * 190f) * 0.3f) * Mathf.Exp(-t * 22f) * 0.55f;
            }
        }

        static void AddHat(float[] d, int start, System.Random rng, float level)
        {
            int len = SampleRate / 25;
            float prev = 0f;
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float n = Noise(rng);
                float hp = n - prev; // crude high-pass
                prev = n;
                d[start + i] += hp * Mathf.Exp(-t * 90f) * level;
            }
        }

        static void AddBass(float[] d, int start, int len, float freq, float level)
        {
            float ph = 0f, lp = 0f, a = Lp(600f);
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                ph += freq / SampleRate;
                lp += (Osc(Wave.Saw, ph) - lp) * a;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 6f);
                d[start + i] += lp * env * level;
            }
        }

        static void AddPad(float[] d, int start, int len, float[] notes, float level)
        {
            for (int i = 0; i < len && start + i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t / 0.25f) * Mathf.Min(1f, (len - i) / (float)(SampleRate / 4));
                float v = 0f;
                foreach (var f in notes) v += Mathf.Sin(t * Tau * f) + 0.3f * Mathf.Sin(t * Tau * f * 2.003f);
                d[start + i] += v * env * level / notes.Length;
            }
        }

        // ------------------------------------------------------------------ export

        /// <summary>16-bit mono PCM WAV bytes (used by the editor's "Export Sound Effects").</summary>
        public static byte[] ToWav(float[] samples)
        {
            int dataBytes = samples.Length * 2;
            var bytes = new byte[44 + dataBytes];
            void Str(int at, string s) { for (int i = 0; i < 4; i++) bytes[at + i] = (byte)s[i]; }
            void I32(int at, int v) { bytes[at] = (byte)v; bytes[at + 1] = (byte)(v >> 8); bytes[at + 2] = (byte)(v >> 16); bytes[at + 3] = (byte)(v >> 24); }
            void I16(int at, int v) { bytes[at] = (byte)v; bytes[at + 1] = (byte)(v >> 8); }
            Str(0, "RIFF"); I32(4, 36 + dataBytes); Str(8, "WAVE");
            Str(12, "fmt "); I32(16, 16); I16(20, 1); I16(22, 1); I32(24, SampleRate); I32(28, SampleRate * 2); I16(32, 2); I16(34, 16);
            Str(36, "data"); I32(40, dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                short v = (short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767);
                I16(44 + i * 2, v);
            }
            return bytes;
        }
    }
}
