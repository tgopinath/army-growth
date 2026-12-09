using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Limits how often a sound can retrigger. With hundreds of soldiers firing, the same clip would
    /// otherwise stack into noise. Pure logic (unit tested).
    /// </summary>
    public sealed class SoundThrottle
    {
        readonly float[] minInterval;
        readonly float[] lastPlayed;

        public SoundThrottle(int count, float defaultInterval)
        {
            minInterval = new float[count];
            lastPlayed = new float[count];
            for (int i = 0; i < count; i++) { minInterval[i] = defaultInterval; lastPlayed[i] = float.NegativeInfinity; }
        }

        public void SetInterval(int id, float seconds) => minInterval[id] = seconds;

        public bool TryPlay(int id, float now)
        {
            if (now - lastPlayed[id] < minInterval[id]) return false;
            lastPlayed[id] = now;
            return true;
        }
    }

    /// <summary>
    /// Plays the synthesised sound effects through a small pool of AudioSources, with per-sound
    /// volume, pitch variation and retrigger limits, plus a looping music track with cross-fades.
    /// Respects the player's sound and music settings.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        const int Voices = 14;

        AudioClip[] clips;
        readonly Dictionary<MusicTrack, AudioClip> music = new Dictionary<MusicTrack, AudioClip>();
        AudioSource[] voices;
        AudioSource musicA, musicB;
        SoundThrottle throttle;
        float[] baseVolume;
        int nextVoice;
        MusicTrack? currentTrack;
        float musicFade = 1f;

        public bool SfxEnabled = true;
        bool musicEnabled = true;

        public bool MusicEnabled
        {
            get => musicEnabled;
            set
            {
                musicEnabled = value;
                if (!value) { musicA.Stop(); musicB.Stop(); currentTrack = null; }
            }
        }

        // Synthesis runs on a worker thread so boot and the first level start never hitch;
        // AudioClips are created on the main thread as soon as the samples are ready.
        System.Threading.Tasks.Task<float[][]> sfxTask;
        readonly Dictionary<MusicTrack, System.Threading.Tasks.Task<float[]>> musicTasks = new Dictionary<MusicTrack, System.Threading.Tasks.Task<float[]>>();
        MusicTrack? wantedTrack;
        static readonly MusicTrack[] Tracks = { MusicTrack.Menu, MusicTrack.Battle };

        public bool Ready => clips != null && clips[0] != null;

        public void Init()
        {
            int n = SfxSynth.Count;
            clips = new AudioClip[n];
            baseVolume = new float[n];
            for (int i = 0; i < n; i++) baseVolume[i] = 0.8f;
            throttle = new SoundThrottle(n, 0.03f);
            sfxTask = System.Threading.Tasks.Task.Run(() =>
            {
                var all = new float[n][];
                for (int i = 0; i < n; i++) all[i] = SfxSynth.Generate((Sfx)i);
                return all;
            });
            foreach (var t in Tracks)
            {
                var track = t;
                musicTasks[t] = System.Threading.Tasks.Task.Run(() => SfxSynth.Music(track));
            }

            // Mix levels and retrigger limits: gunfire is constant, so it sits low and throttled.
            Set(Sfx.Rifle, 0.32f, 0.07f);
            Set(Sfx.MachineGun, 0.26f, 0.05f);
            Set(Sfx.Shotgun, 0.4f, 0.14f);
            Set(Sfx.Rocket, 0.45f, 0.18f);
            Set(Sfx.Laser, 0.35f, 0.1f);
            Set(Sfx.Hit, 0.22f, 0.05f);
            Set(Sfx.EnemyDie, 0.42f, 0.05f);
            Set(Sfx.SoldierDie, 0.35f, 0.06f);
            Set(Sfx.Explosion, 0.75f, 0.12f);
            Set(Sfx.BigExplosion, 0.95f, 0.2f);
            Set(Sfx.Coin, 0.5f, 0.06f);
            Set(Sfx.Click, 0.6f, 0.03f);
            Set(Sfx.Shield, 0.4f, 0.1f);
            Set(Sfx.Warning, 0.55f, 0.3f);
            Set(Sfx.BossRoar, 1f, 0.8f);
            Set(Sfx.Victory, 0.9f, 1f);
            Set(Sfx.Defeat, 0.9f, 1f);

            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = NewSource(false);
            musicA = NewSource(true);
            musicB = NewSource(true);
        }

        void Set(Sfx s, float volume, float interval)
        {
            baseVolume[(int)s] = volume;
            throttle.SetInterval((int)s, interval);
        }

        AudioSource NewSource(bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            return src;
        }

        public void Play(Sfx s, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (!SfxEnabled || !Ready) return;
            if (!throttle.TryPlay((int)s, Time.unscaledTime)) return;
            var src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.PlayOneShot(clips[(int)s], baseVolume[(int)s] * volume);
        }

        /// <summary>Starts (or cross-fades to) a looping track. Generated on first use.</summary>
        public void PlayMusic(MusicTrack track)
        {
            if (!musicEnabled || currentTrack == track) return;
            if (!music.TryGetValue(track, out var clip))
            {
                wantedTrack = track; // starts as soon as its samples are ready (see Update)
                return;
            }
            wantedTrack = null;
            // Swap: B becomes the fading-out old track, A the new one.
            var tmp = musicA;
            musicA = musicB;
            musicB = tmp;
            musicA.clip = clip;
            musicA.volume = 0f;
            musicA.Play();
            musicFade = 0f;
            currentTrack = track;
        }

        void Update()
        {
            PumpGeneration();
            if (musicA == null || musicFade >= 1f) return;
            musicFade = Mathf.Min(1f, musicFade + Time.unscaledDeltaTime / 0.8f);
            const float level = 0.34f;
            musicA.volume = musicFade * level;
            musicB.volume = (1f - musicFade) * level;
            if (musicFade >= 1f) musicB.Stop();
        }

        void PumpGeneration()
        {
            if (sfxTask != null && sfxTask.IsCompleted)
            {
                if (sfxTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    var all = sfxTask.Result;
                    for (int i = 0; i < all.Length; i++)
                    {
                        var clip = AudioClip.Create(((Sfx)i).ToString(), all[i].Length, 1, SfxSynth.SampleRate, false);
                        clip.SetData(all[i], 0);
                        clips[i] = clip;
                    }
                }
                else Debug.LogError("[ArmyGrowth] SFX synthesis failed: " + sfxTask.Exception);
                sfxTask = null;
            }
            if (musicTasks.Count == 0) return;
            foreach (var t in Tracks)
            {
                if (!musicTasks.TryGetValue(t, out var task) || !task.IsCompleted) continue;
                musicTasks.Remove(t);
                if (task.Status != System.Threading.Tasks.TaskStatus.RanToCompletion) { Debug.LogError("[ArmyGrowth] Music synthesis failed: " + task.Exception); continue; }
                music[t] = StreamingClip("Music_" + t, task.Result);
                if (wantedTrack == t) PlayMusic(t);
                break; // one clip per frame keeps the main-thread cost small
            }
        }

        /// <summary>
        /// A looping clip that the audio thread reads straight from the sample array, so creating it
        /// costs nothing on the main thread (a 16 s SetData copy caused a visible hitch).
        /// </summary>
        static AudioClip StreamingClip(string name, float[] data)
        {
            int position = 0;
            return AudioClip.Create(name, data.Length, 1, SfxSynth.SampleRate, true,
                buffer =>
                {
                    for (int i = 0; i < buffer.Length; i++)
                    {
                        buffer[i] = data[position];
                        position = position + 1 >= data.Length ? 0 : position + 1;
                    }
                },
                newPosition => position = newPosition % data.Length);
        }

        public static Sfx WeaponSound(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Shotgun: return Sfx.Shotgun;
                case WeaponType.MachineGun: return Sfx.MachineGun;
                case WeaponType.RocketLauncher: return Sfx.Rocket;
                case WeaponType.Laser: return Sfx.Laser;
                default: return Sfx.Rifle;
            }
        }
    }
}
