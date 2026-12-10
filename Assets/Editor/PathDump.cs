using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>比较 FBX 里的剪辑和生成后的 RT 剪辑，看曲线到底有没有变化。</summary>
[InitializeOnLoad]
public static class PathDump
{
    const string Flag = @"D:\Blender\paths.flag";
    const string LogPath = @"D:\Blender\paths.log";
    const string FbxIdle = "Assets/Models/Character/character_Idle.fbx";
    const string FbxRun = "Assets/Models/Character/character_Run.fbx";
    const string RtIdle = "Assets/Animations/Retargeted/RT_Idle.anim";
    const string RtRun = "Assets/Animations/Retargeted/RT_Run.anim";

    // 改这一行内容可强制重编译
    const string Version = "v3";

    static PathDump()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== paths " + Version + " " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        DumpClip(sb, FbxIdle, "FBX Idle");
        DumpClip(sb, FbxRun, "FBX Run");
        DumpClip(sb, RtIdle, "RT Idle");
        DumpClip(sb, RtRun, "RT Run");
        File.WriteAllText(LogPath, sb.ToString());
    }

    static void DumpClip(StringBuilder sb, string path, string label)
    {
        var asset = AssetDatabase.LoadAssetAtPath<Object>(path);
        if (asset == null) { sb.AppendLine(label + " null"); return; }
        var clips = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (var o in clips)
        {
            var c = o as AnimationClip;
            if (c == null) continue;
            if (c.name.StartsWith("__preview__")) continue;
            var binds = AnimationUtility.GetCurveBindings(c);
            sb.AppendLine($"[{label}] clip={c.name} len={c.length:F3} bindings={binds.Length} legacy={c.legacy} frameRate={c.frameRate}");
            int shown = 0;
            foreach (var b in binds)
            {
                if (!b.propertyName.StartsWith("m_LocalRotation")) continue;
                if (!(b.path == "Armature/Hips" || b.path == "Armature/Hips/LeftUpLeg" || b.path == "Armature/Hips/Spine")) continue;
                var curve = AnimationUtility.GetEditorCurve(c, b);
                var min = float.MaxValue; var max = float.MinValue;
                foreach (var k in curve.keys) { min = Mathf.Min(min, k.value); max = Mathf.Max(max, k.value); }
                sb.AppendLine($"   {b.path}.{b.propertyName} keys={curve.length} min={min:F4} max={max:F4} range={(max - min):F4}");
                if (++shown > 12) break;
            }
        }
    }
}
