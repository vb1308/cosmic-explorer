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
                EditorUtility.DisplayDialog("Cosmic Explorer",
                    $"Game built!\n\n{exe}\n\nCopy the whole Build folder to share or present the game.", "Open folder");
                EditorUtility.RevealInFinder(exe);
            }
            else
            {
                EditorUtility.DisplayDialog("Cosmic Explorer",
                    $"The build did not finish ({report.summary.result}). Check the Console for red errors.", "OK");
            }
        }
    }
}
