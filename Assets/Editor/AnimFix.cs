using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 修复动画控制器里的剪辑引用。
/// 背景：FBX 重新导入后，子资源（AnimationClip）的 fileID 会变，
/// 控制器里旧的引用就会变成空 —— 表现就是角色动不了、卡在一个姿势。
/// </summary>
public static class AnimFix
{
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";
    const string CharacterDir = "Assets/Models/Character";

    [MenuItem("工具/13. 修复动画引用（根治卡住）")]
    public static void FixFromMenu()
    {
        var log = FixAll();
        EditorUtility.DisplayDialog("第 13 步完成", log, "好");
    }

    public static string FixAll()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (ctrl == null) return "找不到控制器，请先执行 工具→2。";

        var map = new Dictionary<string, string>
        {
            { "Idle", "character_Idle" },
            { "Run",  "character_Run"  },
            { "Jump", "character_Jump" },
        };

        // 先保证 Idle/Run 循环、Jump 不循环（FBX 换过内容后 loopTime 会被重置）
        EnsureLoop(CharacterDir + "/character_Idle.fbx", true);
        EnsureLoop(CharacterDir + "/character_Run.fbx", true);
        EnsureLoop(CharacterDir + "/character_Jump.fbx", false);

        var clips = new Dictionary<string, AnimationClip>();
        foreach (var kv in map)
        {
            string path = CharacterDir + "/" + kv.Value + ".fbx";
            // 同一个 FBX 里有两个剪辑：真正的 'Scene' 和 Unity 自动生成的 '__preview__Scene'。
            // 后者不循环、也不受导入设置控制，用它会卡住不动，必须排除。
            var clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip != null) clips[kv.Key] = clip;
        }

        var sm = ctrl.layers[0].stateMachine;
        var sb = new StringBuilder();

        foreach (var cs in sm.states)
        {
            var st = cs.state;
            if (clips.TryGetValue(st.name, out var clip))
            {
                st.motion = clip;
                st.speed = 1f;
                st.writeDefaultValues = true;
                sb.AppendLine($"{st.name} ← {clip.name}（{clip.length:F2} 秒，循环={clip.isLooping}）");
            }
            else
            {
                sb.AppendLine($"{st.name} ← 没找到对应剪辑，请检查 FBX 是否还在");
            }
        }

        // Idle ↔ Run 立刻切换，不要等剪辑播完
        int fixedTransitions = 0;
        foreach (var t in sm.states.SelectMany(s => s.state.transitions))
        {
            if (t.hasExitTime)
            {
                t.hasExitTime = false;
                t.duration = 0.1f;
                fixedTransitions++;
            }
        }
        sb.AppendLine($"修正 {fixedTransitions} 条过渡的等待时间");

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        // 关掉渲染剔除，避免角色移出视野时动画停更
        var anim = Object.FindObjectOfType<Animator>();
        if (anim != null)
        {
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(anim);
            sb.AppendLine("Animator 剔除模式 → AlwaysAnimate");
        }

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

        sb.AppendLine("完成，可以按 Play 了");
        return sb.ToString();
    }

    /// <summary>把某个 FBX 里的动画剪辑设成循环/不循环。</summary>
    static void EnsureLoop(string fbxPath, bool loop)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        var clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i].loopTime != loop) { clips[i].loopTime = loop; changed = true; }
        }
        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }
}
