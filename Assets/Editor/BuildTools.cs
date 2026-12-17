using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Command-line build: Unity.exe -batchmode -projectPath ... -executeMethod Autonomia.EditorTools.BuildTools.BuildWindows -buildOutput C:\path\Autonomia.exe
    /// Master-chat owned (see CLAUDE.md).
    /// </summary>
    public static class BuildTools
    {
        public static void BuildWindows()
        {
            string output = "Build/Autonomia.exe";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-buildOutput") output = args[i + 1];

            PlayerSettings.productName = "Autonomia";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, UnityEditor.Build.ScriptingImplementation.Mono2x);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Autonomia] Build " + report.summary.result + " -> " + output + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
