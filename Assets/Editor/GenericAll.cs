using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把角色相�?FBX 全部设为 Generic 动画类型（带日志与异常捕获）�?/summary>
[InitializeOnLoad]
public static class GenericAll
{
    const string Flag = @"D:\Blender\genericall.flag";
    const string LogPath = @"D:\Blender\genericall.log";
    static readonly string[] Files =
    {
        "Assets/Models/Character/character_rigged.fbx",
        "Assets/Models/Character/character_Idle.fbx",
        "Assets/Models/Character/character_Run.fbx",
        "Assets/Models/Character/character_Jump.fbx",
    };

    static GenericAll()
    {
        File.AppendAllText(LogPath, "boot " + System.DateTime.Now.ToString("HH:mm:ss") + " flag=" + File.Exists(Flag) + "\n");
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== generic " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        try
        {
            foreach (var f in Files)
            {
                var mi = AssetImporter.GetAtPath(f) as ModelImporter;
                if (mi == null) { sb.AppendLine(f + " : no importer"); continue; }
                sb.AppendLine($"{f} old={mi.animationType} setup={mi.avatarSetup}");
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.SaveAndReimport();
                var mi2 = AssetImporter.GetAtPath(f) as ModelImporter;
                sb.AppendLine($"   after={mi2.animationType} setup={mi2.avatarSetup}");
            }
        }
        catch (System.Exception e) { sb.AppendLine("EX " + e); }
        File.AppendAllText(LogPath, sb.ToString());
    }
}
