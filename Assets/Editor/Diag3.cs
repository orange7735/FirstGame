using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>临时：检测到 flag 就进 Play 模式跑 Diag3Runner（处理退出/进入的时序）。</summary>
[InitializeOnLoad]
public static class Diag3
{
    const string FlagPath = @"D:\Blender\diag3.flag";
    const string RunMarker = @"D:\Blender\diag3.run";

    static bool _wantPlay;

    static Diag3()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (_wantPlay)
                {
                    _wantPlay = false;
                    File.WriteAllText(RunMarker, "1");
                    File.AppendAllText(@"D:\Blender\diag3.log", "re-entering playmode\n");
                    EditorApplication.EnterPlaymode();
                }
                return;
            }

            if (state == PlayModeStateChange.ExitingPlayMode && File.Exists(RunMarker))
                File.Delete(RunMarker);
        };

        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        File.WriteAllText(@"D:\Blender\diag3.log", "=== trigger " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n");

        if (EditorApplication.isPlaying)
        {
            _wantPlay = true;
            EditorApplication.ExitPlaymode();
        }
        else
        {
            File.WriteAllText(RunMarker, "1");
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }
    }
}
// t2
// t3
