using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>外部触发：重新从当前 FBX 生成 RT 剪辑并重绑控制器。</summary>
[InitializeOnLoad]
public static class RebuildClips
{
    const string Flag = @"D:\Blender\clips.flag";
    const string LogPath = @"D:\Blender\clips.log";

    static RebuildClips()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Go;
    }

    static void Go()
    {
        CleanClips.Run();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        File.AppendAllText(LogPath, "=== clips rebuilt " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n");
    }
}
// touch2
// t3
