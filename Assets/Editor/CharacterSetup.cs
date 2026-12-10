using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;
using System.Linq;

/// <summary>
/// 一键把 Blender 导出的角色 FBX 配置成 Unity Humanoid + 动画控制器 + 放进场景。
/// 菜单：工具 → 1/2/3 依次点。
/// </summary>
public static class CharacterSetup
{
    const string Dir = "Assets/Models/Character";
    static readonly string[] Fbxs = {
        "character_rigged.fbx", "character_Idle.fbx", "character_Run.fbx", "character_Jump.fbx"
    };
    const string CtrlPath = "Assets/Animations/PlayerAnimator.controller";

    [MenuItem("工具/1. 配置角色导入为 Humanoid", false, 1)]
    public static void Step1_Import()
    {
        int ok = 0;
        foreach (var f in Fbxs)
        {
            string path = Dir + "/" + f;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) { Debug.LogError("[角色] 找不到文件: " + path); continue; }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.importAnimation = true;
            importer.importBlendShapes = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importNormals = ModelImporterNormals.Import;

            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = !f.Contains("Jump");   // 只有跳跃不循环
                c.loopPose = false;
            }
            if (clips.Length > 0) importer.clipAnimations = clips;

            importer.SaveAndReimport();
            ok++;
            Debug.Log("[角色] 已设为 Humanoid: " + f);
        }
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("第 1 步完成",
            ok + " 个 FBX 已设为 Humanoid。\n\n接着点：工具 → 2. 生成动画控制器", "好");
    }

    [MenuItem("工具/2. 生成动画控制器", false, 2)]
    public static void Step2_Controller()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animations"))
            AssetDatabase.CreateFolder("Assets", "Animations");

        AssetDatabase.DeleteAsset(CtrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

        AnimationClip Clip(string f)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(Dir + "/" + f);
            var clip = assets.OfType<AnimationClip>().FirstOrDefault();
            if (clip == null) Debug.LogError("[角色] " + f + " 里没有找到 AnimationClip");
            return clip;
        }

        var idleClip = Clip("character_Idle.fbx");
        var runClip = Clip("character_Run.fbx");
        var jumpClip = Clip("character_Jump.fbx");
        if (idleClip == null || runClip == null || jumpClip == null)
        {
            EditorUtility.DisplayDialog("失败", "动画剪辑没找到。\n请先执行 工具 → 1，等导入完成再执行本步。", "好");
            return;
        }
        idleClip.name = "Idle_Clip";
        runClip.name = "Run_Clip";
        jumpClip.name = "Jump_Clip";

        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.AddState("Idle", new Vector3(300, 120, 0)); idle.motion = idleClip;
        var run = sm.AddState("Run", new Vector3(300, 40, 0)); run.motion = runClip;
        var jump = sm.AddState("Jump", new Vector3(520, 80, 0)); jump.motion = jumpClip;
        sm.defaultState = idle;

        // Idle <-> Run
        var t1 = idle.AddTransition(run);
        t1.hasExitTime = false; t1.duration = 0.12f;
        t1.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

        var t2 = run.AddTransition(idle);
        t2.hasExitTime = false; t2.duration = 0.12f;
        t2.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

        // 任意状态 -> Jump
        var t3 = sm.AddAnyStateTransition(jump);
        t3.hasExitTime = false; t3.duration = 0.05f; t3.canTransitionToSelf = false;
        t3.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

        // Jump -> Idle / Run（落地）
        var t4 = jump.AddTransition(idle);
        t4.hasExitTime = false; t4.duration = 0.12f;
        t4.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        t4.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

        var t5 = jump.AddTransition(run);
        t5.hasExitTime = false; t5.duration = 0.12f;
        t5.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        t5.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

        // 兜底：动画播完也回 Run
        var t6 = jump.AddTransition(run);
        t6.hasExitTime = true; t6.exitTime = 0.95f; t6.duration = 0.1f;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(CtrlPath));
        EditorUtility.DisplayDialog("第 2 步完成",
            "动画控制器已生成：\n" + CtrlPath + "\n\n接着点：工具 → 3. 把角色放进场景", "好");
    }

    /// <summary>按 名字 → 标签 → PlayerMove 组件 的顺序找玩家物体，名字不叫 Player 也能找到。</summary>
    static GameObject FindPlayer()
    {
        var go = GameObject.Find("Player");
        if (go != null) return go;

        try
        {
            var byTag = GameObject.FindWithTag("Player");
            if (byTag != null) return byTag;
        }
        catch { /* 标签没定义就跳过 */ }

        var pm = Object.FindObjectOfType<PlayerMove>();
        if (pm != null) return pm.gameObject;

        var rb = Object.FindObjectOfType<Rigidbody>();
        if (rb != null) return rb.gameObject;

        return null;
    }

    [MenuItem("工具/3. 把角色放进场景", false, 3)]
    public static void Step3_Place()
    {
        var player = FindPlayer();
        if (player == null)
        {
            EditorUtility.DisplayDialog("找不到玩家物体",
                "按名字 Player、标签 Player、PlayerMove 组件都没找到。\n\n" +
                "请先点一下 Hierarchy 里你的角色方块，确认它存在并处于激活状态。", "好");
            return;
        }
        Debug.Log("[角色] 找到玩家物体: " + player.name);

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/character_rigged.fbx");
        if (modelAsset == null)
        {
            EditorUtility.DisplayDialog("找不到模型", "请先执行 工具 → 1。", "好");
            return;
        }

        // 删掉上一次放进去的
        var old = player.transform.Find("CharacterModel");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var inst = (GameObject)Object.Instantiate(modelAsset, player.transform);
        inst.name = "CharacterModel";
        inst.transform.localPosition = new Vector3(0f, -0.5f, 0f); // 脚底对齐方块底部
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(inst, "放置角色模型");

        // 隐藏旧的方块小人外观
        foreach (var mr in player.GetComponentsInChildren<MeshRenderer>(true))
            if (!mr.transform.IsChildOf(inst.transform)) mr.enabled = false;

        // 关掉旧的摆臂脚本（会和 Animator 打架）
        foreach (var mb in player.GetComponents<MonoBehaviour>())
            if (mb != null && mb.GetType().Name == "CharacterAnimator") mb.enabled = false;

        // 挂 Animator 控制器
        var animator = inst.GetComponent<Animator>();
        if (animator == null) animator = inst.AddComponent<Animator>();
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
        if (ctrl != null) animator.runtimeAnimatorController = ctrl;
        animator.applyRootMotion = false;

        // 挂驱动脚本
        if (player.GetComponent<PlayerAnimator>() == null)
            player.AddComponent<PlayerAnimator>();

        EditorUtility.SetDirty(player);
        EditorUtility.DisplayDialog("第 3 步完成",
            "角色已放进场景。\n\n如果角色朝向不对，选中 CharacterModel 调整 Rotation Y。\n现在点 Play 试试！", "好");
    }

    const string TexDir = "Assets/Models/Character/Textures";
    const string MatDir = "Assets/Models/Character/Materials";

    [MenuItem("工具/4. 修复角色材质颜色", false, 4)]
    public static void Step4_Material()
    {
        // 法线图必须按 NormalMap 导入，否则颜色会怪
        var normalPath = TexDir + "/normalMap.png";
        var ti = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }

        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/baseColor.png");
        var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        if (baseTex == null)
        {
            EditorUtility.DisplayDialog("找不到贴图",
                "没有在 " + TexDir + " 找到 baseColor.png。", "好");
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Models/Character/Materials"))
            AssetDatabase.CreateFolder("Assets/Models/Character", "Materials");

        string matPath = MatDir + "/CharacterMat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.shader = Shader.Find("Standard");
        mat.SetTexture("_MainTex", baseTex);
        if (normTex != null)
        {
            mat.SetTexture("_BumpMap", normTex);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", 0.25f);
        mat.SetColor("_Color", Color.white);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        // 应用到场景里的角色
        int applied = 0;
        var player = FindPlayer();
        var model = player != null ? player.transform.Find("CharacterModel") : null;
        if (model != null)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                applied++;
            }
        }

        EditorUtility.DisplayDialog("第 4 步完成",
            "已创建材质：" + matPath + "\n应用到 " + applied + " 个渲染器。\n\n" +
            "如果颜色还是不对，检查贴图导入设置里 baseColor 的 sRGB 是否勾选。", "好");
    }

    [MenuItem("工具/5. 把相机调近", false, 5)]
    public static void Step5_Camera()
    {
        var follow = Object.FindObjectOfType<CameraFollow>();
        if (follow == null)
        {
            EditorUtility.DisplayDialog("找不到相机脚本",
                "Main Camera 上没挂 CameraFollow。", "好");
            return;
        }

        follow.offset = new Vector3(0f, 2.6f, -4.2f);
        follow.smooth = 6f;
        EditorUtility.SetDirty(follow);

        if (follow.target != null)
        {
            follow.transform.position = follow.target.position + follow.offset;
            follow.transform.LookAt(follow.target);
        }

        EditorUtility.DisplayDialog("第 5 步完成",
            "相机已调近：偏移 (0, 2.6, -4.2)，平滑 6。\n\n觉得太近/太远，直接在 Inspector 里改 CameraFollow 的 Offset。", "好");
    }

    const string MixamoDir = "Assets/Models/Animations/Mixamo";

    [MenuItem("工具/6. 导入 Mixamo 动画并套到角色上", false, 6)]
    public static void Step6_Mixamo()
    {
        if (!AssetDatabase.IsValidFolder(MixamoDir))
        {
            EditorUtility.DisplayDialog("还没有文件夹",
                "请先建文件夹：\n" + MixamoDir + "\n然后把下载的 .fbx 放进去。", "好");
            return;
        }

        // 1) 检查我们自己的角色 Avatar 是否存在（Mixamo 动画需要它做运行时重定向）
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Dir + "/character_rigged.fbx")
                                  .OfType<Avatar>().FirstOrDefault();
        if (avatar == null)
        {
            EditorUtility.DisplayDialog("没有 Avatar",
                "没找到角色的 Avatar，请先执行 工具 → 1。", "好");
            return;
        }

        // 2) Mixamo 的 FBX：用自己的骨架生成 Avatar（不要用「复制其他 Avatar」，
        //    因为 Mixamo 骨骼名带 mixamorig: 前缀，和我们的骨架名字对不上）
        var files = Directory.GetFiles(MixamoDir, "*.fbx", SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
            EditorUtility.DisplayDialog("没有动画文件",
                MixamoDir + " 里没有 .fbx 文件。", "好");
            return;
        }

        int ok = 0;
        foreach (var full in files)
        {
            string path = MixamoDir + "/" + Path.GetFileName(full);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) { Debug.LogWarning("[Mixamo] 读不到: " + path); continue; }

            try
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.sourceAvatar = null;
                mi.importAnimation = true;

                string low = Path.GetFileName(full).ToLower();
                bool loop = !(low.Contains("jump") || low.Contains("fall") ||
                              low.Contains("hit") || low.Contains("death") || low.Contains("land"));
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.loopTime = loop;
                    // 关键：把 XZ 位移「烘焙进姿势」，动画原地播放，位移交给代码
                    c.lockRootPositionXZ = true;
                    c.lockRootRotation = false;
                    c.lockRootHeightY = false;
                    c.keepOriginalOrientation = false;
                    c.keepOriginalPositionXZ = false;
                    c.keepOriginalPositionY = true;
                }
                if (clips.Length > 0) mi.clipAnimations = clips;

                mi.SaveAndReimport();
                ok++;
                Debug.Log("[Mixamo] 已重定向: " + Path.GetFileName(full));
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Mixamo] 处理失败 " + Path.GetFileName(full) + " : " + e.Message);
            }
        }

        // 3) 把动画塞进控制器对应状态（按文件名关键词匹配）
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        int mapped = 0;
        if (ctrl != null)
        {
            var sm = ctrl.layers[0].stateMachine;
            var states = sm.states.Select(s => s.state).ToList();

            void TryMap(string keyword, string stateName)
            {
                var file = files.FirstOrDefault(f =>
                    Path.GetFileNameWithoutExtension(f).ToLower().Contains(keyword));
                if (file == null) { Debug.LogWarning("[Mixamo] 没有匹配 '" + keyword + "' 的文件"); return; }

                string path = MixamoDir + "/" + Path.GetFileName(file);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault();
                if (clip == null)
                {
                    Debug.LogError("[Mixamo] " + Path.GetFileName(file) + " 里没有 AnimationClip（Avatar 可能没生成成功）");
                    return;
                }

                var st = states.FirstOrDefault(s => s.name == stateName);
                if (st == null) { Debug.LogError("[Mixamo] 控制器里没有状态 " + stateName); return; }

                st.motion = clip;
                mapped++;
                Debug.Log($"[Mixamo] {stateName} ← {Path.GetFileName(file)} （clip: {clip.name}, {clip.length:F2}s）");
            }

            TryMap("idle", "Idle");
            TryMap("run", "Run");
            TryMap("walk", "Run");       // 走路也先当跑步用
            TryMap("jump", "Jump");
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        EditorUtility.DisplayDialog("第 6 步完成",
            $"已重定向 {ok} 个 Mixamo 动画，\n替换了控制器里 {mapped} 个状态的动作。\n\n" +
            "现在点 Play 看效果。", "好");
    }

    // ==========================================================
    // 工具 / 7. 待机 + 跑步换回自制动画
    // 背景：Mixamo 的跑跳是大步幅动作，套到 1.13 米高、腿长 0.17 米的
    //       Q 版角色上会严重变形；自制动作是按这套骨头幅度调的。
    //       Jump 保留 Mixamo（效果已经不错）。
    // ==========================================================
    [MenuItem("工具/7. 待机/跑步换回自制动画")]
    public static void Step7_UseOwnClips()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (ctrl == null)
        {
            EditorUtility.DisplayDialog("找不到控制器",
                "没有 " + CtrlPath + "\n\n请先执行 工具→2。", "好");
            return;
        }

        var states = ctrl.layers[0].stateMachine.states.Select(s => s.state).ToList();
        int replaced = 0;

        bool Assign(string stateName, string fbxPath)
        {
            var st = states.FirstOrDefault(s => s.name == stateName);
            if (st == null) { Debug.LogError("[自制] 控制器里没有状态 " + stateName); return false; }
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().FirstOrDefault();
            if (clip == null) { Debug.LogError("[自制] 没找到剪辑 " + fbxPath); return false; }
            st.motion = clip;
            replaced++;
            Debug.Log($"[自制] {stateName} ← {Path.GetFileName(fbxPath)} （{clip.length:F2}s）");
            return true;
        }

        Assign("Idle", "Assets/Models/Character/character_Idle.fbx");
        Assign("Run", "Assets/Models/Character/character_Run.fbx");
        // Jump 保持不动：如果它当前还是空着的，就用自制的补上
        var jumpState = states.FirstOrDefault(s => s.name == "Jump");
        if (jumpState != null && jumpState.motion == null)
            Assign("Jump", "Assets/Models/Character/character_Jump.fbx");

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("第 7 步完成",
            $"待机/跑步已换回自制动画（替换 {replaced} 个），Jump 保持 Mixamo。\n\n" +
            "点 Play：站着应该能看到呼吸摆动，走起来腿会摆。", "好");
    }

    // ==========================================================
    // 工具 / 8. 改用 Generic 动画
    // 为什么：Humanoid 会把骨骼旋转换算成"肌肉角度"再换算回来，
    //         我们这套自制骨架的骨轴朝向和标准人形不同，来回换算
    //         会失真（表现就是角色被折弯、卡在一个姿势）。
    //         Generic 不做换算，直接按骨头名字驱动 —— 和 Blender 里
    //         看到的姿势一模一样。
    // 代价：不能再直接套 Mixamo 的 Humanoid 动画（我们现在也不需要）。
    // ==========================================================
    [MenuItem("工具/8. 改用 Generic 动画（和 Blender 一模一样）")]
    public static void Step8_Generic()
    {
        foreach (var f in Fbxs)
        {
            var mi = AssetImporter.GetAtPath(Dir + "/" + f) as ModelImporter;
            if (mi == null) { Debug.LogError("[Generic] 找不到 " + f); continue; }
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.SaveAndReimport();
            Debug.Log("[Generic] 已切换: " + f);
        }

        var player = FindPlayer();
        if (player == null) { EditorUtility.DisplayDialog("找不到 Player", "请先在 Hierarchy 里确认。", "好"); return; }

        var model = player.transform.Find("CharacterModel");
        if (model == null) { EditorUtility.DisplayDialog("找不到 CharacterModel", "请先执行 工具→3。", "好"); return; }

        // Generic 动画按"相对 Animator 的路径"找骨头，所以 Animator 要放在模型根上
        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.gameObject.AddComponent<Animator>();

        var old = player.GetComponent<Animator>();
        if (old != null && old != anim) Object.DestroyImmediate(old);

        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        anim.avatar = null;              // Generic 不需要 Avatar
        anim.applyRootMotion = false;    // 位移由 Rigidbody 负责

        var pa = player.GetComponent<PlayerAnimator>();
        if (pa != null) { pa.animator = anim; EditorUtility.SetDirty(pa); }

        EditorUtility.SetDirty(anim);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("第 8 步完成",
            "已改成 Generic 动画，Animator 已挂到 CharacterModel 上。\n\n" +
            "点 Play。如果角色变成 T 字站着不动，告诉我，我再把 Animator 挪到 Armature 上。", "好");
    }

    // ==========================================================
    // 工具 / 9. 诊断角色（把关键数据打到 Console）
    // ==========================================================
    [MenuItem("工具/9. 诊断角色（看 Console）")]
    public static void Step9_Diag()
    {
        var player = FindPlayer();
        if (player == null) { Debug.LogError("[诊断] 找不到 Player"); return; }

        var model = player.transform.Find("CharacterModel");
        if (model == null) { Debug.LogError("[诊断] 找不到 CharacterModel"); return; }

        Debug.Log("========== 角色诊断开始 ==========");
        Debug.Log("[诊断] Player=" + player.name + "  位置=" + player.transform.position);
        Debug.Log("[诊断] CharacterModel 局部旋转=" + model.localRotation.eulerAngles
                  + "  局部缩放=" + model.localScale);

        var arm = model.Find("Armature");
        if (arm != null)
            Debug.Log("[诊断] Armature 局部旋转=" + arm.localRotation.eulerAngles
                      + "  世界旋转=" + arm.rotation.eulerAngles);
        else
            Debug.LogWarning("[诊断] 没有名为 Armature 的子物体");

        var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr != null)
        {
            Debug.Log("[诊断] 蒙皮网格 世界包围盒 尺寸=" + smr.bounds.size
                      + "  rootBone=" + (smr.rootBone != null ? smr.rootBone.name : "null")
                      + "  bones=" + (smr.bones != null ? smr.bones.Length : 0));
        }

        string[] names = { "Hips", "Spine", "Head", "LeftFoot", "RightFoot", "LeftHand" };
        var all = model.GetComponentsInChildren<Transform>(true);
        foreach (var n in names)
        {
            var t = all.FirstOrDefault(x => x.name == n);
            if (t == null) { Debug.LogWarning("[诊断] 找不到骨骼 " + n); continue; }
            Debug.Log($"[诊断] {n} 世界坐标={t.position}  局部={t.localPosition}");
        }

        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = player.GetComponent<Animator>();
        if (anim == null) { Debug.LogError("[诊断] 没有 Animator"); return; }
        Debug.Log("[诊断] Animator 在 " + anim.gameObject.name
                  + "  enabled=" + anim.enabled
                  + "  avatar=" + (anim.avatar != null ? anim.avatar.name : "null")
                  + "  culling=" + anim.cullingMode
                  + "  controller=" + (anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "null"));

        var ctrl = anim.runtimeAnimatorController as AnimatorController;
        if (ctrl != null)
        {
            foreach (var c in ctrl.animationClips)
            {
                if (c == null) { Debug.LogWarning("[诊断] 控制器里有一个空 clip"); continue; }
                var binds = AnimationUtility.GetCurveBindings(c);
                Debug.Log($"[诊断] clip '{c.name}' 长度={c.length:F2}s 绑定数={binds.Length} legacy={c.legacy}");
                foreach (var b in binds.Take(5))
                    Debug.Log($"        path='{b.path}'  type={b.type}  prop={b.propertyName}");
            }
            foreach (var s in ctrl.layers[0].stateMachine.states)
                Debug.Log("[诊断] 状态 " + s.state.name + "  motion="
                          + (s.state.motion != null ? s.state.motion.name : "null"));
        }
        Debug.Log("========== 角色诊断结束 ==========");
    }

    // ==========================================================
    // 工具 / 10. 对比"剪辑里的旋转"和"静止姿势的旋转"
    // 目的：确认 FBX 动画曲线存的是"相对静止姿势的增量"还是"绝对旋转"。
    //       如果两者相差很大（接近某个骨头的静止旋转），说明 Unity 把增量
    //       当成了绝对值 —— 这就是角色被折弯的原因。
    // ==========================================================
    static Quaternion SampleRot(AnimationClip clip, string bonePath, float t, out bool ok)
    {
        var b = EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), "m_LocalRotation.x");
        var cx = AnimationUtility.GetEditorCurve(clip, b);
        b.propertyName = "m_LocalRotation.y";
        var cy = AnimationUtility.GetEditorCurve(clip, b);
        b.propertyName = "m_LocalRotation.z";
        var cz = AnimationUtility.GetEditorCurve(clip, b);
        b.propertyName = "m_LocalRotation.w";
        var cw = AnimationUtility.GetEditorCurve(clip, b);
        if (cx == null || cy == null || cz == null || cw == null) { ok = false; return Quaternion.identity; }
        ok = true;
        return new Quaternion(cx.Evaluate(t), cy.Evaluate(t), cz.Evaluate(t), cw.Evaluate(t));
    }

    static Vector3 SamplePos(AnimationClip clip, string bonePath, float t, out bool ok)
    {
        Vector3 v = Vector3.zero;
        ok = false;
        string[] ch = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        var arr = new float[3];
        for (int i = 0; i < 3; i++)
        {
            var b = EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), ch[i]);
            var c = AnimationUtility.GetEditorCurve(clip, b);
            if (c == null) return v;
            arr[i] = c.Evaluate(t);
        }
        ok = true;
        v.Set(arr[0], arr[1], arr[2]);
        return v;
    }

    [MenuItem("工具/10. 对比剪辑旋转与静止姿势")]
    public static void Step10_Compare()
    {
        var player = FindPlayer();
        if (player == null) { Debug.LogError("[对比] 找不到 Player"); return; }
        var model = player.transform.Find("CharacterModel");
        if (model == null) { Debug.LogError("[对比] 找不到 CharacterModel"); return; }

        string[] clips = { "character_Idle", "character_Run", "character_Jump" };
        string[] bones = { "Armature/Hips", "Armature/Hips/Spine", "Armature/Hips/Head",
                           "Armature/Hips/LeftUpLeg", "Armature/Hips/RightUpLeg" };

        Debug.Log("========== 剪辑 vs 静止姿势 ==========");
        foreach (var cn in clips)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(Dir + "/" + cn + ".fbx")
                                      .OfType<AnimationClip>().FirstOrDefault();
            if (clip == null) { Debug.LogWarning("[对比] 没找到 " + cn); continue; }
            Debug.Log($"[对比] ===== {cn}  length={clip.length:F2} =====");
            foreach (var bp in bones)
            {
                var tr = model.Find(bp);
                if (tr == null) { Debug.LogWarning("[对比] 场景里找不到 " + bp); continue; }

                bool okR, okP;
                Quaternion qClip = SampleRot(clip, bp, 0f, out okR);
                Vector3 pClip = SamplePos(clip, bp, 0f, out okP);
                if (!okR) { Debug.LogWarning("[对比] " + bp + " 剪辑里没有旋转曲线"); continue; }

                Quaternion qRest = tr.localRotation;
                float angle = Quaternion.Angle(qClip, qRest);
                Debug.Log($"[对比] {bp}");
                Debug.Log($"        剪辑 t=0 旋转={qClip.eulerAngles}  (x={qClip.x:F4} y={qClip.y:F4} z={qClip.z:F4} w={qClip.w:F4})");
                Debug.Log($"        静止 旋转   ={qRest.eulerAngles}  (x={qRest.x:F4} y={qRest.y:F4} z={qRest.z:F4} w={qRest.w:F4})");
                Debug.Log($"        两者夹角   ={angle:F2} 度");
                if (okP)
                    Debug.Log($"        剪辑 t=0 位置={pClip}   静止位置={tr.localPosition}   差={(pClip - tr.localPosition).magnitude:F3}");
            }
        }
        Debug.Log("========== 对比结束 ==========");
    }

    // ==========================================================
    // 工具 / 11. 给跳跃状态加一条"超时自动退出"
    // 作用：不管落地判定是否成功，Jump 播放完都会回到 Idle，
    //       避免角色永远卡在跳跃动画的最后一帧。
    // ==========================================================
    [MenuItem("工具/11. 修复跳跃卡住（加自动退出）")]
    public static void Step11_JumpExit()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (ctrl == null) { EditorUtility.DisplayDialog("找不到控制器", "请先执行 工具→2。", "好"); return; }

        var sm = ctrl.layers[0].stateMachine;
        var states = sm.states.Select(s => s.state).ToList();
        var jump = states.FirstOrDefault(s => s.name == "Jump");
        var idle = states.FirstOrDefault(s => s.name == "Idle");
        var run = states.FirstOrDefault(s => s.name == "Run");

        if (jump == null || idle == null)
        {
            EditorUtility.DisplayDialog("状态不全", "控制器里缺 Jump 或 Idle 状态。", "好");
            return;
        }

        int added = 0;
        void AddTimeout(AnimatorState from, AnimatorState to)
        {
            if (from == null || to == null) return;
            bool exists = from.transitions.Any(t => t.destinationState == to && !HasConditions(t));
            if (exists) return;
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.95f;
            t.duration = 0.15f;
            t.hasFixedDuration = true;
            added++;
        }

        AddTimeout(jump, idle);
        AddTimeout(jump, run);

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("第 11 步完成",
            added > 0
                ? $"已给 Jump 加了 {added} 条「播完自动退出」的过渡。\n\n现在跳跃不会再卡住。"
                : "Jump 已经有自动退出的过渡了，不需要再加。", "好");
    }

    static bool HasConditions(AnimatorStateTransition t)
    {
        return t.conditions != null && t.conditions.Length > 0;
    }
}
