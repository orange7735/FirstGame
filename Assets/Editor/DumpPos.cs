using UnityEngine;
using UnityEditor;

/// <summary>把玩家/模型/相机/跑道的世界坐标写出来，排查“角色偏右”。flag = D:\Blender\pos.flag</summary>
[InitializeOnLoad]
public static class DumpPos
{
    const string FlagPath = @"D:\Blender\pos.flag";
    const string LogPath = @"D:\Blender\pos.log";

    static DumpPos() { EditorApplication.delayCall += Tick; }

    static void Tick()
    {
        if (!System.IO.File.Exists(FlagPath)) return;
        System.IO.File.Delete(FlagPath);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== DumpPos " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");

        var player = Object.FindObjectOfType<RunnerController>();
        if (player != null)
        {
            sb.AppendLine("player go = " + player.name + " pos=" + player.transform.position);
            var model = player.transform.Find("CharacterModel");
            if (model != null)
            {
                sb.AppendLine("CharacterModel localPos=" + model.localPosition + " worldPos=" + model.position + " localScale=" + model.localScale);
                var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null) sb.AppendLine("SMR bounds center=" + smr.bounds.center + " size=" + smr.bounds.size);
            }
            var bc = player.GetComponent<BoxCollider>();
            if (bc != null) sb.AppendLine("BoxCollider center=" + bc.center + " size=" + bc.size);
        }

        var cam = Camera.main;
        if (cam != null)
        {
            sb.AppendLine("camera pos=" + cam.transform.position + " rot=" + cam.transform.eulerAngles);
        }

        var tm = Object.FindObjectOfType<TrackManager>();
        if (tm != null)
        {
            var chunk = GameObject.Find("Chunk_00");
            if (chunk != null) sb.AppendLine("Chunk_00 pos=" + chunk.transform.position);
        }

        System.IO.File.AppendAllText(LogPath, sb.ToString());
    }
}
