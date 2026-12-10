using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性自动修复：检测到标记文件时，自动执行 AnimFix（重绑动画引用），
/// 然后自动进 Play 模式采样动画状态并截图，最后自动退出 Play。
/// 全程不需要用户点任何按钮。
/// </summary>
[InitializeOnLoad]
public static class AutoFix
{
    const string FlagPath = @"D:\Blender\rebind_once.flag";
    const string LogPath = @"D:\Blender\unity_autofix.log";

    static AutoFix()
    {
        EditorApplication.delayCall += TryRun;
    }

    static void Log(string s)
    {
        File.AppendAllText(LogPath, s + "\n");
    }

    static void TryRun()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);

        File.WriteAllText(LogPath, "");
        Log("=== autofix start " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");

        try
        {
            Log(AnimFix.FixAll());
        }
        catch (System.Exception e)
        {
            Log("FIX ERROR " + e);
        }

        EditorApplication.delayCall += EnterAndSample;
    }

    static void EnterAndSample()
    {
        var player = GameObject.Find("Cube");
        var model = player != null ? player.transform.Find("CharacterModel") : null;
        if (player != null) Log($"Player pos={player.transform.position} active={player.activeInHierarchy}");
        if (model != null) Log($"CharacterModel localPos={model.localPosition} localRot={model.localEulerAngles}");

        try
        {
            EditorApplication.EnterPlaymode();
            Log("entered playmode");
        }
        catch (System.Exception e)
        {
            Log("PLAY ERROR " + e);
            return;
        }

        double start = EditorApplication.timeSinceStartup;
        bool captured = false;

        EditorApplication.update += OnUpdate;

        void OnUpdate()
        {
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.timeSinceStartup - start > 1.0)
                {
                    Log("not playing, abort sampling");
                    EditorApplication.update -= OnUpdate;
                }
                return;
            }

            double elapsed = EditorApplication.timeSinceStartup - start;
            if (elapsed < 2.0) return;

            if (!captured)
            {
                captured = true;
                var anim = Object.FindObjectOfType<Animator>();
                if (anim != null)
                {
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    var infos = anim.GetCurrentAnimatorClipInfo(0);
                    Log($"state={st.shortNameHash} normalized={st.normalizedTime:F3} speed={st.speed:F2} clipCount={infos.Length}");
                    foreach (var i in infos)
                        Log("  clip=" + (i.clip != null ? i.clip.name + " len=" + i.clip.length.ToString("F2") : "null") + " weight=" + i.weight.ToString("F2"));
                    Log("avatar=" + (anim.avatar != null ? anim.avatar.name : "null") + " human=" + (anim.avatar != null && anim.avatar.isHuman));
                    var smr = anim.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr != null) Log("smr bounds center=" + smr.bounds.center + " size=" + smr.bounds.size);
                }
                else Log("no animator");
                ScreenCapture.CaptureScreenshot(@"D:\Blender\diag\autoplay.png");
                Log("screenshot requested");
            }

            if (elapsed > 4.0)
            {
                EditorApplication.update -= OnUpdate;
                try { EditorApplication.ExitPlaymode(); } catch { }
                Log("=== autofix end ===");
            }
        }
    }
}
// trigger 2
