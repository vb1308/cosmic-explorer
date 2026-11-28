using System.IO;
using UnityEditor;
using UnityEngine;

namespace CosmicExplorer.EditorTools
{
    /// <summary>
    /// Cosmic Explorer → Record Demo Video: plays the game on autopilot and saves Recordings/demo_raw.mp4.
    /// </summary>
    public static class DemoRecorderMenu
    {
        [MenuItem("Cosmic Explorer/Record Demo Video")]
        public static void Record()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Cosmic Explorer", "Stop Play mode first, then choose Record Demo Video again.", "OK");
                return;
            }
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "demo.flag"), "record");
            foreach (var f in new[] { "demo_raw.mp4", "demo_events.txt" })
            {
                string p = Path.Combine(folder, f);
                if (File.Exists(p)) File.Delete(p);
            }
            EditorApplication.isPlaying = true;
        }
    }
}
