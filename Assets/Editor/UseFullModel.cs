using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>用"模型+动画一体"的 FBX：设为 Generic，并把控制器三个状态绑到同一文件里的剪辑。</summary>
[InitializeOnLoad]
public static class UseFullModel
{
    const string Flag = @"D:\Blender\fullmodel.flag";
    const string LogPath = @"D:\Blender\fullmodel.log";
    const string ModelPath = "Assets/Models/Character/character_rigged.fbx";
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";

    static UseFullModel()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== full model " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        try
        {
            var mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            sb.AppendLine("importer=" + (mi != null) + " type=" + (mi != null ? mi.animationType.ToString() : "-"));
            if (mi != null)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.SaveAndReimport();
            }
            AssetDatabase.Refresh();

            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            foreach (var c in clips)
                sb.AppendLine($"clip {c.name} len={c.length:F2} bindings={AnimationUtility.GetCurveBindings(c).Length}");

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            if (ctrl == null) { sb.AppendLine("controller null"); return; }
            var sm = ctrl.layers[0].stateMachine;
            foreach (var cs in sm.states)
            {
                var match = clips.FirstOrDefault(c => c.name.ToLower().Contains(cs.state.name.ToLower()));
                if (match == null) { sb.AppendLine($"{cs.state.name}: no clip"); continue; }
                cs.state.motion = match;
                cs.state.speed = 1f;
                cs.state.writeDefaultValues = true;
                sb.AppendLine($"{cs.state.name} <- {match.name} ({match.length:F2}s)");
            }
            foreach (var t in sm.states.SelectMany(s => s.state.transitions))
            {
                if (t.hasExitTime) { t.hasExitTime = false; t.duration = 0.1f; }
            }
            EditorUtility.SetDirty(ctrl);

            var anim = Object.FindObjectOfType<Animator>();
            if (anim != null) { anim.avatar = null; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; EditorUtility.SetDirty(anim); }

            AssetDatabase.SaveAssets();
            sb.AppendLine("saved");
        }
        catch (System.Exception e) { sb.AppendLine("EX " + e); }
        finally { File.AppendAllText(LogPath, sb.ToString()); Debug.Log("[UseFullModel]\n" + sb); }
    }
}
