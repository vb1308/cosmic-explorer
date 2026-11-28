using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor.Media;
#endif

namespace CosmicExplorer
{
    /// <summary>
    /// Records the Game view into an MP4 (editor only), one frame every 1/30 s of game time,
    /// and writes a log of every sound effect so the soundtrack can be rebuilt afterwards.
    /// </summary>
    public class DemoCapture : MonoBehaviour
    {
        public static DemoCapture Active { get; private set; }
        public const int Fps = 30;

        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));

        readonly List<string> events = new List<string>();
        float startTime = -1f;
        bool stopping;
        int frames;
#if UNITY_EDITOR
        MediaEncoder encoder;
        Texture2D frame;
        int width, height;
#endif

        void Awake()
        {
            Active = this;
            Directory.CreateDirectory(Folder);
            Time.captureFramerate = Fps;
            StartCoroutine(CaptureLoop());
        }

        public static void LogSound(string name, float volume)
        {
            if (Active == null || Active.startTime < 0f) return;
            Active.events.Add($"{Time.time - Active.startTime:0.000}\t{name}\t{volume:0.00}");
        }

        public static void LogMark(string what)
        {
            if (Active == null || Active.startTime < 0f) return;
            Active.events.Add($"{Time.time - Active.startTime:0.000}\t#{what}\t0");
        }

        IEnumerator CaptureLoop()
        {
            var eof = new WaitForEndOfFrame();
            while (!stopping)
            {
                yield return eof;
                if (stopping) break;
                AddFrame();
            }
        }

        void AddFrame()
        {
#if UNITY_EDITOR
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot == null) return;
            if (encoder == null)
            {
                width = shot.width & ~1;
                height = shot.height & ~1;
                frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var attr = new VideoTrackAttributes
                {
                    frameRate = new MediaRational(Fps),
                    width = (uint)width,
                    height = (uint)height,
                    includeAlpha = false,
                    bitRateMode = UnityEditor.VideoBitrateMode.High
                };
                encoder = new MediaEncoder(Path.Combine(Folder, "demo_raw.mp4"), attr);
                startTime = Time.time;
                events.Add($"0.000\t#start {width}x{height}\t0");
            }
            if (shot.width >= width && shot.height >= height)
            {
                if (shot.width == width && shot.height == height && shot.format == TextureFormat.RGBA32)
                    encoder.AddFrame(shot);
                else
                {
                    frame.SetPixels(shot.GetPixels(0, 0, width, height));
                    frame.Apply(false);
                    encoder.AddFrame(frame);
                }
                frames++;
            }
            Destroy(shot);
#endif
        }

        public void Stop()
        {
            if (stopping) return;
            stopping = true;
            events.Add($"{Time.time - startTime:0.000}\t#end {frames} frames\t0");
            File.WriteAllLines(Path.Combine(Folder, "demo_events.txt"), events);
#if UNITY_EDITOR
            encoder?.Dispose();
            encoder = null;
#endif
            Time.captureFramerate = 0;
            Active = null;
        }

        void OnDestroy() { Stop(); }
    }
}
