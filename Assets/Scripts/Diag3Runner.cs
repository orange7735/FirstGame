using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>临时诊断 v3：对比动画前后骨骼变化，并从正面渲染，判断角色姿势是否正常。</summary>
public class Diag3Runner : MonoBehaviour
{
    const string RunMarker = @"D:\Blender\diag3.run";
    const string LogPath = @"D:\Blender\diag3.log";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(RunMarker)) return;
        var go = new GameObject("Diag3Runner");
        DontDestroyOnLoad(go);
        go.AddComponent<Diag3Runner>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(0.4f);

        var sb = new StringBuilder();
        sb.AppendLine("=== runtime diag v3 ===");
        var player = GameObject.Find("Cube");
        var model = player != null ? player.transform.Find("CharacterModel") : null;
        var anim = model != null ? model.GetComponent<Animator>() : Object.FindObjectOfType<Animator>();

        if (anim != null)
        {
            var infos = anim.GetCurrentAnimatorClipInfo(0);
            sb.AppendLine($"state={anim.GetCurrentAnimatorStateInfo(0).normalizedTime:F2} clips={infos.Length}");
            foreach (var i in infos) sb.AppendLine($"  clip={(i.clip != null ? i.clip.name + " " + i.clip.length.ToString("F2") + "s" : "null")}");
        }
        else sb.AppendLine("no animator");

        var arm = model != null ? model.Find("Armature") : null;
        var hips = arm != null ? arm.Find("Hips") : null;
        var spine = hips != null ? hips.Find("Spine") : null;
        var lUp = hips != null ? hips.Find("LeftUpLeg") : null;
        var lArm = spine != null ? spine.Find("Chest/LeftArm") : null;
        var head = spine != null ? spine.Find("Chest/Neck/Head") : null;

        sb.AppendLine("t0.4 Hips=" + Rot(hips) + " Spine=" + Rot(spine) + " LUpLeg=" + Rot(lUp) + " LArm=" + Rot(lArm));
        yield return new WaitForSeconds(0.8f);
        sb.AppendLine("t1.2 Hips=" + Rot(hips) + " Spine=" + Rot(spine) + " LUpLeg=" + Rot(lUp) + " LArm=" + Rot(lArm));
        if (head != null) sb.AppendLine("Head world=" + head.position + " Hips world=" + (hips != null ? hips.position : Vector3.zero));

        RenderFromFront(@"D:\Blender\diag\front_anim.png");
        RenderTo(@"D:\Blender\diag\play_anim.png");

        if (anim != null)
        {
            anim.enabled = false;
            yield return new WaitForSeconds(0.3f);
            sb.AppendLine("static Hips=" + Rot(hips) + " Spine=" + Rot(spine) + " LUpLeg=" + Rot(lUp));
            RenderFromFront(@"D:\Blender\diag\front_static.png");
        }

        File.AppendAllText(LogPath, sb.ToString());

#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#endif
    }

    static string Rot(Transform t) => t == null ? "null" : t.localEulerAngles.ToString("F1");

    static void RenderFromFront(string path)
    {
        var player = GameObject.Find("Cube");
        if (player == null) return;
        var go = new GameObject("frontcam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var target = player.transform.position + Vector3.up * 0.6f;
        go.transform.position = target + new Vector3(0f, 0.35f, -2.2f);
        go.transform.LookAt(target);
        var rt = new RenderTexture(600, 800, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(600, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 600, 800), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.Destroy(go);
    }

    static void RenderTo(string path)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var rt = new RenderTexture(640, 800, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(640, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 640, 800), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
    }
}
