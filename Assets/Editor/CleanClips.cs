using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 把 FBX 里的动画剪辑"洗"成独立的 .anim 资产，并丢掉里面的根节点曲线。
/// 背景：Blender 导出的每个动画 FBX 都会顺手写一条 Armature 物体本身的动画曲线
/// （旋转是 0）。模型里的 Armature 节点因为坐标轴转换带着 -90° 的旋转，
/// 这条曲线一覆盖，整个角色就会前折 90°——就是你在 Game 视图里看到的那个姿势。
/// 把根曲线去掉，只保留骨骼曲线，角色就正常了。
/// </summary>
public static class CleanClips
{
    const string SrcDir = "Assets/Models/Character";
    const string OutDir = "Assets/Animations/Retargeted";
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";

    [MenuItem("工具/14. 清理动画根曲线（角色不再折着）")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(OutDir))
            AssetDatabase.CreateFolder("Assets/Animations", "Retargeted");

        var map = new[]
        {
            new { state = "Idle", file = "character_Idle", loop = true },
            new { state = "Run",  file = "character_Run",  loop = true },
            new { state = "Jump", file = "character_Jump", loop = false },
        };

        var sb = new StringBuilder();
        var newClips = new Dictionary<string, AnimationClip>();

        foreach (var m in map)
        {
            string srcPath = SrcDir + "/" + m.file + ".fbx";
            var src = AssetDatabase.LoadAllAssetsAtPath(srcPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (src == null)
            {
                sb.AppendLine($"{m.state}: 找不到源剪辑，跳过");
                continue;
            }

            var dst = new AnimationClip { name = "RT_" + m.state, frameRate = src.frameRate };

            int copied = 0, skipped = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                // path 为空 = 作用于 Animator 所在物体；path 为 "Armature" = 作用于骨架根节点。
                // 这两类曲线都会把模型自带的节点旋转覆盖掉，必须跳过。
                if (string.IsNullOrEmpty(b.path) || b.path == "Armature")
                {
                    skipped++;
                    continue;
                }
                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve != null)
                {
                    AnimationUtility.SetEditorCurve(dst, b, curve);
                    copied++;
                }
            }

            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(src))
            {
                if (string.IsNullOrEmpty(b.path) || b.path == "Armature") continue;
                AnimationUtility.SetObjectReferenceCurve(dst, b, AnimationUtility.GetObjectReferenceCurve(src, b));
            }

            var settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = m.loop;
            settings.loopBlend = m.loop;
            AnimationUtility.SetAnimationClipSettings(dst, settings);
            dst.wrapMode = m.loop ? WrapMode.Loop : WrapMode.Clamp;

            string outPath = $"{OutDir}/RT_{m.state}.anim";
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(dst, outPath);
            newClips[m.state] = dst;
            sb.AppendLine($"{m.state}: 复制 {copied} 条骨骼曲线，丢掉 {skipped} 条根曲线，长度 {dst.length:F2} 秒");
        }

        AssetDatabase.SaveAssets();

        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (ctrl != null)
        {
            var sm = ctrl.layers[0].stateMachine;
            foreach (var cs in sm.states)
            {
                if (newClips.TryGetValue(cs.state.name, out var clip))
                {
                    cs.state.motion = clip;
                    cs.state.writeDefaultValues = true;
                    cs.state.speed = 1f;
                }
            }

            foreach (var t in sm.states.SelectMany(s => s.state.transitions))
            {
                if (t.hasExitTime)
                {
                    t.hasExitTime = false;
                    t.duration = 0.1f;
                }
            }

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            sb.AppendLine("控制器已指向新的剪辑");
        }
        else
        {
            sb.AppendLine("没找到控制器 PlayerAnimator.controller");
        }

        var anim = Object.FindObjectOfType<Animator>();
        if (anim != null)
        {
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(anim);
        }

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.IsValid())
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        }

        sb.AppendLine("\n完成，按 Play 试试");
        System.IO.File.AppendAllText(@"D:\Blender\clips_detail.log", "=== " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n" + sb);
        Debug.Log("[CleanClips]\n" + sb);
    }
}
