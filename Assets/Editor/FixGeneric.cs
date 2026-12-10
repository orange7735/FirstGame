using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>临时：把角色改回 Generic 播放（去掉 Humanoid 的肌肉重定向），再自动进 Play 采样。</summary>
[InitializeOnLoad]
public static class FixGeneric
{
    const string FlagPath = @"D:\Blender\generic.flag";
    const string RunMarker = @"D:\Blender\diag3.run";
    const string LogPath = @"D:\Blender\generic.log";
    const string ModelPath = "Assets/Models/Character/character_rigged.fbx";
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";

    static bool _wantPlay;

    static FixGeneric()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && _wantPlay)
            {
                _wantPlay = false;
                File.WriteAllText(RunMarker, "1");
                EditorApplication.EnterPlaymode();
            }
            if (state == PlayModeStateChange.ExitingPlayMode && File.Exists(RunMarker))
                File.Delete(RunMarker);
        };

        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);

        var sb = new StringBuilder();
        sb.AppendLine("=== fix generic " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");

        var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (imp != null)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.SaveAndReimport();
            sb.AppendLine($"模型 Rig → Generic（avatarSetup={imp.avatarSetup}）");
        }

        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (ctrl != null)
        {
            var sm = ctrl.layers[0].stateMachine;
            foreach (var cs in sm.states)
            {
                string path = "Assets/Animations/Retargeted/RT_" + cs.state.name + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null)
                {
                    cs.state.motion = clip;
                    sb.AppendLine($"{cs.state.name} ← {clip.name}（{clip.length:F2}s loop={clip.isLooping}）");
                }
                else sb.AppendLine($"{cs.state.name} ← 缺 {path}");
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        var anim = Object.FindObjectOfType<Animator>();
        if (anim != null)
        {
            anim.avatar = null;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(anim);
            sb.AppendLine("Animator.avatar → null");
        }

        File.WriteAllText(LogPath, sb.ToString());

        if (EditorApplication.isPlaying) { _wantPlay = true; EditorApplication.ExitPlaymode(); }
        else { File.WriteAllText(RunMarker, "1"); EditorApplication.delayCall += () => EditorApplication.EnterPlaymode(); }
    }
}
// t1
