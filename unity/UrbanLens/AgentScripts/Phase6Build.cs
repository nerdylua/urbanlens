using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// Phase 6: Windows x64 standalone build of SampleScene into unity/UrbanLens/Build/UrbanLens (git-ignored), a fallback
/// for the presentation if the editor misbehaves on the college machine. Edit Mode only. Writes Build/build_report.txt.
public static class Phase6Build
{
    public static string Run()
    {
        var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build"));
        Directory.CreateDirectory(root);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = Path.Combine(root, "UrbanLens", "UrbanLens.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var r = BuildPipeline.BuildPlayer(opts);
        var s = r.summary;
        var msg = $"result {s.result}; errors {s.totalErrors}; warnings {s.totalWarnings}; size {s.totalSize / (1024 * 1024)} MB; " +
                  $"time {s.totalTime.TotalMinutes:F1} min; output {opts.locationPathName}";
        foreach (var step in r.steps)
            foreach (var m in step.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception) msg += "\nERROR " + m.content;
        File.WriteAllText(Path.Combine(root, "build_report.txt"), msg);
        return msg;
    }
}
