using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>临时诊断：进 Play 采样骨骼真实姿势 + 出图。</summary>
[InitializeOnLoad]
public static class Diag2
{
    const string FlagPath = @"D:\Blender\diag2.flag";
    const string LogPath = @"D:\Blender\diag2.log";

    static Diag2()
    {
        EditorApplication.delayCall += TryRun;
    }

    static void Log(string s) => File.AppendAllText(LogPath, s + "\n");

    static void TryRun()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        File.WriteAllText(LogPath, "=== diag2 " + System.DateTime.Now.ToString("HH:mm:ss") + " ===\n");

        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();

        EditorApplication.delayCall += () =>
        {
            try { EditorApplication.EnterPlaymode(); Log("entered playmode"); }
            catch (System.Exception e) { Log("play error " + e); return; }

            double start = EditorApplication.timeSinceStartup;
            bool done = false;

            EditorApplication.update += Tick;

            void Tick()
            {
                if (!EditorApplication.isPlaying) return;
                double elapsed = EditorApplication.timeSinceStartup - start;
                if (elapsed < 2.0 || done) return;
                done = true;

                var sb = new StringBuilder();

                var player = GameObject.Find("Cube");
                if (player != null) sb.AppendLine($"player pos={player.transform.position}");

                var model = player != null ? player.transform.Find("CharacterModel") : null;
                if (model != null)
                {
                    sb.AppendLine($"CharacterModel localPos={model.localPosition} localRot={model.localEulerAngles} worldRot={model.rotation.eulerAngles}");
                    var arm = model.Find("Armature");
                    if (arm != null) sb.AppendLine($"Armature localRot={arm.localEulerAngles} worldRot={arm.rotation.eulerAngles} localPos={arm.localPosition}");
                }

                var anim = Object.FindObjectOfType<Animator>();
                if (anim != null)
                {
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    var infos = anim.GetCurrentAnimatorClipInfo(0);
                    sb.AppendLine($"state norm={st.normalizedTime:F2} clipCount={infos.Length}");
                    foreach (var i in infos) sb.AppendLine($"  clip={(i.clip != null ? i.clip.name : "null")} w={i.weight:F2}");

                    var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    var head = anim.GetBoneTransform(HumanBodyBones.Head);
                    var lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var lUp = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);

                    if (hips != null) sb.AppendLine($"Hips world={hips.position} localRot={hips.localEulerAngles}");
                    if (head != null) sb.AppendLine($"Head world={head.position}");
                    if (lFoot != null) sb.AppendLine($"LeftFoot world={lFoot.position}");
                    if (lUp != null) sb.AppendLine($"LeftUpLeg world={lUp.position}");

                    if (hips != null && head != null)
                    {
                        var v = head.position - hips.position;
                        sb.AppendLine($"Hips->Head={v} 与竖直夹角={Vector3.Angle(v, Vector3.up):F1}°");
                    }

                    sb.AppendLine("bone names:");
                    foreach (var b in anim.GetComponentsInChildren<Transform>(true))
                        sb.AppendLine("  " + b.name);
                }

                var smr = Object.FindObjectOfType<SkinnedMeshRenderer>();
                if (smr != null) sb.AppendLine($"smr bounds center={smr.bounds.center} size={smr.bounds.size}");

                // 出图：直接把主相机渲染到 RenderTexture
                var cam = Camera.main;
                if (cam != null)
                {
                    var rt = new RenderTexture(640, 800, 24);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(640, 800, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 640, 800), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(@"D:\Blender\diag\play2.png", tex.EncodeToPNG());
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    sb.AppendLine("rendered play2.png");
                }

                Log(sb.ToString());

                EditorApplication.update -= Tick;
                EditorApplication.ExitPlaymode();
                Log("=== done ===");
            }
        };
    }
}
// touch 1
