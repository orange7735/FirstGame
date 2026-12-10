using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>调跑酷参数：相机高度/距离、初始速度。flag = D:\Blender\runnertune.flag</summary>
[InitializeOnLoad]
public static class TuneRunner
{
    const string FlagPath = @"D:\Blender\runnertune.flag";
    const string LogPath = @"D:\Blender\runnertune.log";

    static TuneRunner() { EditorApplication.delayCall += Tick; }

    static void Tick()
    {
        if (!System.IO.File.Exists(FlagPath)) return;
        System.IO.File.Delete(FlagPath);

        var log = "=== TuneRunner " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n";

        var cam = Object.FindObjectOfType<RunnerCamera>();
        if (cam != null)
        {
            cam.offset = new Vector3(0f, 4.3f, -8.6f);
            cam.smooth = 8f;
            EditorUtility.SetDirty(cam);
            log += "camera offset=(0,4.3,-8.6)\n";
        }

        var rc = Object.FindObjectOfType<RunnerController>();
        if (rc != null)
        {
            rc.startSpeed = 7f;
            rc.maxSpeed = 15f;
            rc.speed = 7f;
            EditorUtility.SetDirty(rc);
            log += "speed 7→15\n";
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        log += "saved\n";
        System.IO.File.AppendAllText(LogPath, log);
    }
}
