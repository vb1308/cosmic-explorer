using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Music, engine hum and sound effects. Clips live in Resources/Audio.
    /// Created automatically at runtime by GameManager.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        public float musicVolume = 0.35f;
        public float sfxVolume = 0.8f;

        AudioSource music, engine, sfx;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        bool wasBoosting;

        public static void Ensure()
        {
            if (I != null) return;
            new GameObject("Audio").AddComponent<AudioManager>();
        }

        public static void Play(string name, float volume = 1f)
        {
            if (I == null) return;
            DemoCapture.LogSound(name, volume);
            var c = I.Load(name);
            if (c != null) I.sfx.PlayOneShot(c, volume);
        }

        void Awake()
        {
            I = this;
            music = MakeSource(true, musicVolume);
            engine = MakeSource(true, 0f);
            sfx = MakeSource(false, sfxVolume);
            music.clip = Load("music");
            if (music.clip) music.Play();
            engine.clip = Load("engine");
            if (engine.clip) engine.Play();
        }

        AudioSource MakeSource(bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = loop;
            s.volume = volume;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        AudioClip Load(string name)
        {
            if (!clips.TryGetValue(name, out var c))
            {
                c = Resources.Load<AudioClip>("Audio/" + name);
                clips[name] = c;
            }
            return c;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.ship == null) return;
            float speed01 = Mathf.Clamp01(gm.ship.Speed / gm.ship.boostSpeed);
            bool flying = gm.Current == GameManager.State.Flying;
            float targetVol = flying ? 0.06f + speed01 * 0.3f : 0.03f;
            float dt = Time.deltaTime;
            engine.volume = Mathf.Lerp(engine.volume, targetVol, 1f - Mathf.Exp(-4f * dt));
            engine.pitch = Mathf.Lerp(engine.pitch, 0.7f + speed01 * 1.0f, 1f - Mathf.Exp(-3f * dt));

            if (gm.ship.Boosting && !wasBoosting) Play("boost", 0.6f);
            wasBoosting = gm.ship.Boosting;
        }
    }
}
