using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把程序化动画参数写进场景里的组件（改默认值不会影响已存在的实例）。</summary>
[InitializeOnLoad]
public static class TuneProc
{
    const string Flag = @"D:\Blender\tune.flag";
    const string LogPath = @"D:\Blender\tune.log";

    static TuneProc()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== tune " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");

        var player = GameObject.Find("Cube");
        var comp = player != null ? player.GetComponent<PlayerProceduralAnim>() : null;
        sb.AppendLine("comp=" + (comp != null));
        if (comp != null)
        {
            comp.legSwing = 26f;
            comp.kneeBend = 34f;
            comp.armSwing = 20f;
            comp.leanAngle = 4f;
            comp.bobHeight = 0.02f;

            comp.legSwingRun = 28f;
            comp.kneeBendRun = 100f;
            comp.armSwingRun = 18f;
            comp.leanAngleRun = 8f;
            comp.bobHeightRun = 0.11f;
            comp.elbowBendWalk = 15f;
            comp.elbowBendRun = 75f;
            comp.armFlareRun = 12f;
            comp.swayRun = 5f;
            comp.headNodRun = 6f;

            comp.jumpTuck = 30f;
            comp.phasePerMeter = 2.2f;
            comp.phasePerMeterRun = 4.2f;
            EditorUtility.SetDirty(comp);
            sb.AppendLine("params set: cute run (leg=28 knee=100 arm=18 lean=8 hop=0.11 cadence=4.2)");
        }

        var cam = Object.FindObjectOfType<CameraFollow>();
        if (cam != null)
        {
            cam.offset = new Vector3(0f, 2.2f, -5.0f);
            cam.smooth = 8f;
            EditorUtility.SetDirty(cam);
            sb.AppendLine("camera offset set");
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        sb.AppendLine("saved");
        File.AppendAllText(LogPath, sb.ToString());
    }
}
// touch 160354
// touch 160433
// touch 160800
