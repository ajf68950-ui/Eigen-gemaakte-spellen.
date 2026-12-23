using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FF.Setup
{
    /// <summary>
    /// Bouwen met één klik:
    ///  - Windows-spel  -> Builds/Windows/FrontlineForge.exe
    ///  - Linux-server  -> Builds/LinuxServer/FrontlineForgeServer (voor Docker op ZimaOS)
    /// De Linux-server heeft de module "Linux Dedicated Server Build Support"
    /// nodig (Unity Hub > Installs > tandwiel > Add modules).
    /// </summary>
    public static class FFBuild
    {
        static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;

        [MenuItem("Frontline Forge/Bouw Windows-spel", priority = 20)]
        public static void BuildWindows()
        {
            Build(new BuildPlayerOptions
            {
                scenes = new[] { FFSetup.ScenePath },
                locationPathName = Path.Combine(ProjectRoot, "Builds/Windows/FrontlineForge.exe"),
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None,
            }, "Windows-spel");
        }

        [MenuItem("Frontline Forge/Bouw Linux-server (Docker)", priority = 21)]
        public static void BuildLinuxServer()
        {
            Build(new BuildPlayerOptions
            {
                scenes = new[] { FFSetup.ScenePath },
                locationPathName = Path.Combine(ProjectRoot, "Builds/LinuxServer/FrontlineForgeServer"),
                target = BuildTarget.StandaloneLinux64,
                subtarget = (int)StandaloneBuildSubtarget.Server,
                options = BuildOptions.None,
            }, "Linux-server");
        }

        [MenuItem("Frontline Forge/Open map met builds", priority = 40)]
        public static void OpenBuilds()
        {
            var dir = Path.Combine(ProjectRoot, "Builds");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        static void Build(BuildPlayerOptions opt, string what)
        {
            if (!File.Exists(FFSetup.ScenePath)) FFSetup.SetupProject();
            Directory.CreateDirectory(Path.GetDirectoryName(opt.locationPathName));
            var report = BuildPipeline.BuildPlayer(opt);
            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Frontline Forge] {what} klaar: {opt.locationPathName} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} s)");
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(opt.locationPathName);
            }
            else
            {
                Debug.LogError($"[Frontline Forge] {what} bouwen mislukt ({s.result}). Kijk in de Console voor de fout." +
                               (opt.target == BuildTarget.StandaloneLinux64 ? " Is de module 'Linux Dedicated Server Build Support' geïnstalleerd?" : ""));
            }
        }

        /// <summary>Voor de commandoregel: Unity -batchmode -quit -projectPath . -executeMethod FF.Setup.FFBuild.BuildLinuxServerCli</summary>
        public static void BuildLinuxServerCli() => BuildLinuxServer();
        public static void BuildWindowsCli() => BuildWindows();
    }
}
