using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 一次性把场景改造成跑酷：删旧平地/金币，玩家换成 RunnerController，相机换成 RunnerCamera，
/// 生成 TrackManager 与 HUD。由 D:\Blender\runner.flag 触发。
/// </summary>
[InitializeOnLoad]
public static class SetupRunner
{
    const string FlagPath = @"D:\Blender\runner.flag";
    const string LogPath = @"D:\Blender\runner_setup.log";

    static SetupRunner()
    {
        EditorApplication.delayCall += Tick;
    }

    static void Tick()
    {
        if (!System.IO.File.Exists(FlagPath)) return;
        System.IO.File.Delete(FlagPath);

        var log = new System.Text.StringBuilder();
        log.AppendLine("=== SetupRunner " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");

        var scene = EditorSceneManager.GetActiveScene();

        // 1) 删除旧平地（Plane）
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name == "Plane" || t.name == "Ground")
            {
                log.AppendLine("删除 " + t.name);
                Object.DestroyImmediate(t.gameObject);
            }
        }

        // 2) 删除旧金币（名字形如 coin / coin (1)）
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name.StartsWith("coin"))
            {
                log.AppendLine("删除金币 " + t.name);
                Object.DestroyImmediate(t.gameObject);
            }
        }

        // 3) 旧 GameManager（OnGUI 计分）与 Canvas 胜利提示，先停用
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name == "GameManager" || t.name == "Canvas" || t.name == "EventSystem")
            {
                t.gameObject.SetActive(false);
                log.AppendLine("停用 " + t.name);
            }
        }

        // 4) 玩家：去掉旧的 PlayerMove / CharacterAnimator，挂 RunnerController
        var player = GameObject.Find("Cube");
        if (player == null)
        {
            foreach (var pm in Object.FindObjectsOfType<PlayerMove>()) player = pm.gameObject;
        }
        if (player != null)
        {
            log.AppendLine("玩家 = " + player.name);

            var pm2 = player.GetComponent<PlayerMove>();
            if (pm2 != null) { Object.DestroyImmediate(pm2); log.AppendLine("移除 PlayerMove"); }

            var ca = player.GetComponent<CharacterAnimator>();
            if (ca != null) { Object.DestroyImmediate(ca); log.AppendLine("移除 CharacterAnimator"); }

            var rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = true;
                rb.constraints = RigidbodyConstraints.FreezeRotation;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (player.GetComponent<RunnerController>() == null)
            {
                player.AddComponent<RunnerController>();
                log.AppendLine("添加 RunnerController");
            }
            player.transform.position = new Vector3(0f, 0.5f, 0f);
            player.transform.rotation = Quaternion.identity;
        }
        else log.AppendLine("!! 没找到玩家");

        // 5) 相机：去掉 CameraFollow，挂 RunnerCamera
        var cam = Camera.main;
        if (cam != null)
        {
            var cf = cam.GetComponent<CameraFollow>();
            if (cf != null) { Object.DestroyImmediate(cf); log.AppendLine("移除 CameraFollow"); }
            if (cam.GetComponent<RunnerCamera>() == null)
            {
                cam.gameObject.AddComponent<RunnerCamera>();
                log.AppendLine("添加 RunnerCamera");
            }
            cam.transform.position = new Vector3(0f, 3.7f, -7f);
            cam.transform.LookAt(new Vector3(0f, 1f, 8f));
        }
        else log.AppendLine("!! 没找到主相机");

        // 6) TrackManager + HUD
        if (GameObject.Find("TrackManager") == null)
        {
            var tm = new GameObject("TrackManager");
            tm.AddComponent<TrackManager>();
            log.AppendLine("创建 TrackManager");
        }
        if (GameObject.Find("RunnerHUD") == null)
        {
            var hud = new GameObject("RunnerHUD");
            hud.AddComponent<RunnerHUD>();
            log.AppendLine("创建 RunnerHUD");
        }

        // 7) 保存
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("saved");

        System.IO.File.AppendAllText(LogPath, log.ToString());
    }
}
