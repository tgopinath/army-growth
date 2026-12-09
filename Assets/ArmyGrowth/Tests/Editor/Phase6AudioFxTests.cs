using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase6AudioFxTests
    {
        static float Rms(float[] d)
        {
            double sum = 0;
            foreach (var v in d) sum += v * v;
            return (float)System.Math.Sqrt(sum / d.Length);
        }

        [Test]
        public void EverySoundIsAudible_InRange_AndShort([Values] Sfx s)
        {
            var d = SfxSynth.Generate(s);
            float seconds = d.Length / (float)SfxSynth.SampleRate;
            Assert.That(seconds, Is.InRange(0.03f, 2f), $"{s} length {seconds:0.00}s");
            float peak = 0f;
            foreach (var v in d)
            {
                Assert.IsFalse(float.IsNaN(v), $"{s} has NaN");
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Assert.LessOrEqual(peak, 0.91f, $"{s} clips");
            Assert.Greater(peak, 0.5f, $"{s} too quiet after normalisation");
            Assert.Greater(Rms(d), 0.02f, $"{s} is nearly silent");
            Assert.Less(Mathf.Abs(d[0]), 0.05f, $"{s} starts with a click");
            Assert.Less(Mathf.Abs(d[d.Length - 1]), 0.05f, $"{s} ends with a click");
        }

        [Test]
        public void SoundsAreDeterministic()
        {
            var a = SfxSynth.Generate(Sfx.Explosion);
            var b = SfxSynth.Generate(Sfx.Explosion);
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i += 97) Assert.AreEqual(a[i], b[i]);
        }

        [Test]
        public void MusicLoopsAreExactBarLengths([Values] MusicTrack t)
        {
            var d = SfxSynth.Music(t);
            float bpm = t == MusicTrack.Battle ? 128f : 96f;
            float expected = 8 * 4 * 60f / bpm;
            Assert.AreEqual(expected, d.Length / (float)SfxSynth.SampleRate, 0.01f);
            Assert.Greater(Rms(d), 0.05f);
        }

        [Test]
        public void WavHeaderIsValid()
        {
            var samples = SfxSynth.Generate(Sfx.Click);
            var wav = SfxSynth.ToWav(samples);
            Assert.AreEqual(44 + samples.Length * 2, wav.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            Assert.AreEqual(SfxSynth.SampleRate, System.BitConverter.ToInt32(wav, 24));
            Assert.AreEqual(16, System.BitConverter.ToInt16(wav, 34));
        }

        [Test]
        public void Throttle_LimitsRetriggers()
        {
            var t = new SoundThrottle(2, 0.1f);
            Assert.IsTrue(t.TryPlay(0, 1.00f));
            Assert.IsFalse(t.TryPlay(0, 1.05f));
            Assert.IsTrue(t.TryPlay(1, 1.05f), "sounds are throttled independently");
            Assert.IsTrue(t.TryPlay(0, 1.11f));
            t.SetInterval(1, 0f);
            Assert.IsTrue(t.TryPlay(1, 1.05f));
        }

        [Test]
        public void Effects_PoolRecyclesAndExpires()
        {
            var fx = new Effects(1);
            for (int i = 0; i < 400; i++) fx.Explosion(new Vector3(0f, 1f, i), 3f);
            fx.Tick(0.016f);
            Assert.AreEqual(Effects.Capacity, fx.Alive, "overflow recycles the oldest particles instead of growing");
            for (int i = 0; i < 400; i++) fx.Tick(0.05f);
            Assert.AreEqual(0, fx.Alive, "everything expires");
        }

        [Test]
        public void Effects_DensityScalesCounts()
        {
            var full = new Effects(1);
            var low = new Effects(1) { Density = 0.25f };
            full.Confetti(Vector3.zero, 80);
            low.Confetti(Vector3.zero, 80);
            full.Tick(0f);
            low.Tick(0f);
            Assert.Greater(full.Alive, low.Alive * 3);
        }

        [Test]
        public void Settings_DefaultOn_AndPersist()
        {
            var p = new PlayerProfile();
            Assert.IsTrue(p.soundOn && p.musicOn && p.vibrationOn);
            p.musicOn = false;
            var copy = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            Assert.IsFalse(copy.musicOn);
            Assert.IsTrue(copy.soundOn);
        }
    }
}
