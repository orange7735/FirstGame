using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>重建角色实例：删掉被“存坏姿势”的 CharacterModel，从 FBX 重新实例化。</summary>
[InitializeOnLoad]
public static class Rebuild
{
    const string Flag = @"D:\Blender\rebuild.flag";
    const string LogPath = @"D:\Blender\rebuild.log";
    const string ModelPath = "Assets/Models/Character/character_rigged.fbx";
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";

    static Rebuild()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static GameObject FindPlayer()
    {
        var go = GameObject.Find("Player");
        if (go != null) return go;
        var pm = Object.FindObjectOfType<PlayerMove>();
        if (pm != null) return pm.gameObject;
        var rb = Object.FindObjectOfType<Rigidbody>();
        if (rb != null) return rb.gameObject;
        foreach (var g in Object.FindObjectsOfType<Transform>())
        {
            try { if (g.CompareTag("Player")) return g.gameObject; } catch { }
        }
        return null;
    }

    static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== rebuild " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        try
        {
            var player = FindPlayer();
            if (player == null) { sb.AppendLine("player not found"); return; }

            var old = player.transform.Find("CharacterModel");
            if (old != null)
            {
                sb.AppendLine("destroy old CharacterModel (bones=" + old.GetComponentsInChildren<Transform>().Length + ")");
                Object.DestroyImmediate(old.gameObject);
            }
            else sb.AppendLine("no old CharacterModel");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            sb.AppendLine("prefab=" + (prefab != null ? prefab.name : "null"));
            if (prefab == null) return;

            var inst = Object.Instantiate(prefab);
            inst.name = "CharacterModel";
            inst.transform.SetParent(player.transform, false);
            inst.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var arm = inst.transform.Find("Armature");
            var hips = arm != null ? arm.Find("Hips") : null;
            var neck = hips != null ? hips.Find("Spine/Chest/Neck") : null;
            var head = neck != null ? neck.Find("Head") : null;
            if (hips != null) sb.AppendLine($"fresh Hips localRot={hips.localEulerAngles} world={hips.position}");
            if (head != null) sb.AppendLine($"fresh Head world={head.position}");

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
            anim.avatar = null;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            sb.AppendLine("animator controller=" + (anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "null"));

            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorSceneManager.SaveOpenScenes();
            sb.AppendLine("saved");
        }
        catch (System.Exception e) { sb.AppendLine("EX " + e); }
        finally { File.AppendAllText(LogPath, sb.ToString()); }
    }
}
// touch
