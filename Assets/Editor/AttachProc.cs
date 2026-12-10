using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>给玩家挂上程序化动画脚本，并关掉 Animator。</summary>
[InitializeOnLoad]
public static class AttachProc
{
    const string Flag = @"D:\Blender\proc.flag";
    const string LogPath = @"D:\Blender\proc.log";

    static AttachProc()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== proc " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        var player = GameObject.Find("Cube");
        sb.AppendLine("player=" + (player != null));
        if (player == null) { File.AppendAllText(LogPath, sb.ToString()); return; }

        var model = player.transform.Find("CharacterModel");
        sb.AppendLine("model=" + (model != null));

        var anim = model != null ? model.GetComponent<Animator>() : null;
        if (anim != null) { anim.enabled = false; sb.AppendLine("animator disabled"); }

        var comp = player.GetComponent<PlayerProceduralAnim>();
        if (comp == null) comp = player.AddComponent<PlayerProceduralAnim>();
        comp.model = model;
        comp.enabled = true;
        sb.AppendLine("added PlayerProceduralAnim");

        // 让预制体里那个旧的方块动画脚本闭嘴
        var old = player.GetComponent<CharacterAnimator>();
        if (old != null) { old.enabled = false; sb.AppendLine("CharacterAnimator disabled"); }

        EditorUtility.SetDirty(player);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        sb.AppendLine("saved");

        File.AppendAllText(LogPath, sb.ToString());
    }
}
// touch 153036
