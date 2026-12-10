using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class DebugOn
{
    const string FlagPath = @"D:\Blender\dbg.flag";
    const string LogPath = @"D:\Blender\dbg_on.log";

    static DebugOn()
    {
        EditorApplication.delayCall += Tick;
    }

    static void Tick()
    {
        if (!System.IO.File.Exists(FlagPath)) return;
        System.IO.File.Delete(FlagPath);
        System.IO.File.AppendAllText(LogPath, "=== DebugOn " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n");

        var proc = Object.FindObjectOfType<PlayerProceduralAnim>(true);
        if (proc == null) { System.IO.File.AppendAllText(LogPath, "no proc\n"); return; }
        proc.debugLog = true;
        EditorUtility.SetDirty(proc);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        System.IO.File.AppendAllText(LogPath, "debugLog=True\n");
    }
}
