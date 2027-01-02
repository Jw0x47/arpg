using System;
using System.IO;
using Ashenfall.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashenfall.Editor
{
    public static class ArpgProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Ashenfall/Initialize Project")]
        public static void InitializeProject()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlayerSettings.companyName = "Ashenfall";
            PlayerSettings.productName = "Ashenfall";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject(nameof(GameBootstrapper)).AddComponent<GameBootstrapper>();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Cannot save {ScenePath}");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"Initialized Ashenfall at {ScenePath}");
        }

        public static void BuildLinux64() =>
            Build(BuildTarget.StandaloneLinux64, "Builds/Linux64/Ashenfall.x86_64");

        public static void BuildWin64() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/Win64/Ashenfall.exe");

        public static void BuildAllStandalone()
        {
            BuildLinux64();
            BuildWin64();
        }

        static void Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, path, target, BuildOptions.None);
            if (report == null || report.summary.result != BuildResult.Succeeded || !File.Exists(path))
                throw new InvalidOperationException($"Build failed for {target}: {report?.summary.result}, {report?.summary.totalErrors} errors");
            string dataDir = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_Data");
            Directory.CreateDirectory(dataDir);
            string sha = Ashenfall.Core.BuildStamp.ResolveGitShortSha(Directory.GetCurrentDirectory()) ?? "devbuild";
            string serial = "AF-" + sha.ToUpperInvariant();
            string stampJson = $"{{\"version\":\"{Ashenfall.Core.BuildStamp.Version}\",\"commit\":\"{sha}\",\"serial\":\"{serial}\",\"builtAtUtc\":\"{DateTime.UtcNow:o}\"}}\n";
            File.WriteAllText(Path.Combine(dataDir, "build-stamp.json"), stampJson);
            Debug.Log($"Built {path} ({report.summary.totalSize} bytes) [{Ashenfall.Core.BuildStamp.Version} / {serial}]");
        }
    }
}
