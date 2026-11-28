using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CosmicExplorer.EditorTools
{
    /// <summary>Menu "Cosmic Explorer > Build Windows Game (.exe)": makes a playable game in the Build folder.</summary>
    public static class BuildMenu
    {
        const string ScenePath = "Assets/CosmicExplorer/Scenes/Space.unity";

        /// <summary>Zips the build (without Unity's debug backup folder) for itch.io / GitHub releases.</summary>
        static string MakeZip(string buildDir, string zipPath)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (var file in Directory.GetFiles(buildDir, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(buildDir.Length + 1).Replace('\\', '/');
                    if (rel.Contains("DontShipItWithYourGame")) continue;
                    System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip, file, "CosmicExplorer/" + rel,
                        System.IO.Compression.CompressionLevel.Optimal);
                }
            }
            return zipPath;
        }

        [MenuItem("Cosmic Explorer/Build Windows Game (.exe)")]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Cosmic Explorer", "Run 'Cosmic Explorer > Build Game Scene' first.", "OK");
                return;
            }
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PlayerSettings.productName = "Cosmic Explorer";
            PlayerSettings.companyName = "Vishnu Bargav";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(projectRoot, "Build");
            Directory.CreateDirectory(outDir);
            string exe = Path.Combine(outDir, "CosmicExplorer.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                string zip = MakeZip(outDir, Path.Combine(projectRoot, "CosmicExplorer.zip"));
                EditorUtility.DisplayDialog("Cosmic Explorer",
                    $"Game built!\n\n{exe}\n\nShareable ZIP: {zip}", "Open folder");
                EditorUtility.RevealInFinder(zip);
            }
            else
            {
                EditorUtility.DisplayDialog("Cosmic Explorer",
                    $"The build did not finish ({report.summary.result}). Check the Console for red errors.", "OK");
            }
        }
    }
}
