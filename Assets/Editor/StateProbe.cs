using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把编辑器的实时状态写到文件，便于外部自动化判断（是否在 Play / 是否在编译）。</summary>
[InitializeOnLoad]
public static class StateProbe
{
    const string Path = @"D:\Blender\state.txt";

    static StateProbe()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            var t = System.DateTime.Now.ToString("HH:mm:ss");
            File.WriteAllText(Path,
                $"playing={EditorApplication.isPlaying} compiling={EditorApplication.isCompiling} " +
                $"updating={EditorApplication.isUpdating} time={t} frames={Time.frameCount}");
        }
        catch { }
    }
}
