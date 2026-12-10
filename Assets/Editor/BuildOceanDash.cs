using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 一键打包脚本：
/// 1) 预热并锁定全部运行时 Shader 与材质变体（防止打包后天空/海面/粒子/发光材质丢失变紫）；
/// 2) 配置应用名《碧浪逐风》与大肥鱼图标；
/// 3) 构建 Windows 电脑版 (.exe) 与 Android 手机版 (.apk) 到 D:\TuanjieProjects\碧浪逐风。
/// </summary>
public static class BuildOceanDash
{
    const string OutputRoot = @"D:\TuanjieProjects\碧浪逐风";
    const string ScenePath = "Assets/Scenes/SampleScene.scene";

    [MenuItem("Tools/碧浪逐风/1. 打包电脑版 (Windows EXE)")]
    public static void BuildWindowsPC()
    {
        PrepareProjectForBuild();

        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;

        string pcDir = Path.Combine(OutputRoot, "电脑版_PC");
        Directory.CreateDirectory(pcDir);
        string exePath = Path.Combine(pcDir, "碧浪逐风.exe");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log("[BuildOceanDash] 开始打包 Windows 电脑版 -> " + exePath);
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[BuildOceanDash] Windows 电脑版打包失败: result=" + report.summary.result + " errors=" + report.summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        CleanDoNotShipFolders(pcDir);
        Debug.Log("[BuildOceanDash] Windows 电脑版打包成功！大小(bytes)=" + report.summary.totalSize);
    }

    [MenuItem("Tools/碧浪逐风/2. 打包手机版 (Android APK)")]
    public static void BuildAndroidAPK()
    {
        PrepareProjectForBuild();
        ConfigureAndroidToolchainPaths();

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.oceandash.dafeiyu");
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 1;

        // 手机版锁定横屏（支持左右自动旋转横屏），完整呈现三车道与两侧海景
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        // 使用 IL2CPP + ARM64 & ARMv7，兼容所有现代纯 64 位安卓手机与旧款手机
        string ndkRoot = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/NDK");
        if (Directory.Exists(ndkRoot))
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        }
        else
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.Mono2x);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        }

        string mobileDir = Path.Combine(OutputRoot, "手机版_Android");
        Directory.CreateDirectory(mobileDir);
        string apkPath = Path.Combine(mobileDir, "碧浪逐风.apk");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        Debug.Log("[BuildOceanDash] 开始打包 Android 手机版 -> " + apkPath);
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[BuildOceanDash] Android 手机版打包失败: result=" + report.summary.result + " errors=" + report.summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(2);
            return;
        }

        Debug.Log("[BuildOceanDash] Android 手机版打包成功！大小(bytes)=" + report.summary.totalSize);
    }

    static void ConfigureAndroidToolchainPaths()
    {
        string engineRoot = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer");
        string sdk = Path.Combine(engineRoot, "SDK");
        string ndk = Path.Combine(engineRoot, "NDK");
        string jdk = Path.Combine(engineRoot, "OpenJDK");

        if (Directory.Exists(sdk))
        {
            EditorPrefs.SetBool("SdkUseEmbedded", true);
            EditorPrefs.SetString("AndroidSdkRoot", sdk.Replace('\\', '/'));
        }
        if (Directory.Exists(ndk))
        {
            EditorPrefs.SetBool("NdkUseEmbedded", true);
            EditorPrefs.SetString("AndroidNdkRoot", ndk.Replace('\\', '/'));
        }
        if (Directory.Exists(jdk))
        {
            EditorPrefs.SetBool("JdkUseEmbedded", true);
            EditorPrefs.SetString("JdkPath", jdk.Replace('\\', '/'));
        }
    }

    static void PrepareProjectForBuild()
    {
        PlayerSettings.companyName = "OceanDash";
        PlayerSettings.productName = "碧浪逐风";

        // 应用大肥鱼图标（若已导入 Assets/Textures/AppIcon.png）
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/AppIcon.png");
        if (icon != null)
        {
            SetGroupIcons(BuildTargetGroup.Standalone, icon);
            SetGroupIcons(BuildTargetGroup.Android, icon);
        }

        EnsureShadersAndWarmupMaterials();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifySceneScripts();
    }

    static void VerifySceneScripts()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new System.Exception("[BuildOceanDash] 无法打开场景: " + ScenePath);

        if (Object.FindObjectOfType<RunnerController>(true) == null)
            throw new System.Exception("[BuildOceanDash] 场景缺少有效的 RunnerController 组件！");
        if (Object.FindObjectOfType<TrackManager>(true) == null)
            throw new System.Exception("[BuildOceanDash] 场景缺少有效的 TrackManager 组件！");
        if (Object.FindObjectOfType<RunnerHUD>(true) == null)
            throw new System.Exception("[BuildOceanDash] 场景缺少有效的 RunnerHUD 组件！");
        if (Object.FindObjectOfType<RunnerCamera>(true) == null)
            throw new System.Exception("[BuildOceanDash] 场景缺少有效的 RunnerCamera 组件！");
        if (Object.FindObjectOfType<PlayerProceduralAnim>(true) == null)
            throw new System.Exception("[BuildOceanDash] 场景缺少有效的 PlayerProceduralAnim 组件！");

        Debug.Log("[BuildOceanDash] 场景脚本校验全部通过！");
    }

    static void SetGroupIcons(BuildTargetGroup group, Texture2D icon)
    {
        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(group);
        if (sizes == null || sizes.Length == 0) return;
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < icons.Length; i++) icons[i] = icon;
        PlayerSettings.SetIconsForTargetGroup(group, icons);
    }

    static void EnsureShadersAndWarmupMaterials()
    {
        string[] shaderNames =
        {
            "Runner/OceanSky",
            "Runner/StylizedOcean",
            "Legacy Shaders/Particles/Additive",
            "Legacy Shaders/Particles/Alpha Blended"
        };

        // 1) 将所有运行时 Shader 加入 Always Included Shaders，确保 Shader.Find 永不返回 null
        Object[] gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gfxAssets != null && gfxAssets.Length > 0)
        {
            var so = new SerializedObject(gfxAssets[0]);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr != null && arr.isArray)
            {
                foreach (string sName in shaderNames)
                {
                    Shader sh = Shader.Find(sName);
                    if (sh == null) continue;
                    bool exists = false;
                    for (int i = 0; i < arr.arraySize; i++)
                    {
                        if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { exists = true; break; }
                    }
                    if (!exists)
                    {
                        int idx = arr.arraySize;
                        arr.InsertArrayElementAtIndex(idx);
                        arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 2) 在 Resources/ShaderWarmup 生成带实际 Keyword 变体的材质，防止 Standard 自发光/透明变体被裁剪
        const string dir = "Assets/Resources/ShaderWarmup";
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        var dummyTex = Texture2D.whiteTexture;
        SaveWarmupMat(dir + "/Warmup_OceanSky.mat", "Runner/OceanSky", null);
        SaveWarmupMat(dir + "/Warmup_StylizedOcean.mat", "Runner/StylizedOcean", null);
        SaveWarmupMat(dir + "/Warmup_ParticleAdd.mat", "Legacy Shaders/Particles/Additive", m => m.mainTexture = dummyTex);
        SaveWarmupMat(dir + "/Warmup_ParticleAlpha.mat", "Legacy Shaders/Particles/Alpha Blended", m => m.mainTexture = dummyTex);

        SaveWarmupMat(dir + "/Warmup_StdOpaqueTex.mat", "Standard", m =>
        {
            m.mainTexture = dummyTex;
        });
        SaveWarmupMat(dir + "/Warmup_StdEmission.mat", "Standard", m =>
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
        });
        SaveWarmupMat(dir + "/Warmup_StdEmissionTex.mat", "Standard", m =>
        {
            m.mainTexture = dummyTex;
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", dummyTex);
            m.SetColor("_EmissionColor", Color.white);
        });
        SaveWarmupMat(dir + "/Warmup_StdTransparent.mat", "Standard", m =>
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.cyan);
            m.renderQueue = 3000;
        });
    }

    static void SaveWarmupMat(string assetPath, string shaderName, System.Action<Material> configure)
    {
        Shader sh = Shader.Find(shaderName);
        if (sh == null) return;
        Material m = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (m == null)
        {
            m = new Material(sh);
            configure?.Invoke(m);
            AssetDatabase.CreateAsset(m, assetPath);
        }
        else
        {
            m.shader = sh;
            configure?.Invoke(m);
            EditorUtility.SetDirty(m);
        }
    }

    static void CleanDoNotShipFolders(string buildDir)
    {
        foreach (string sub in Directory.GetDirectories(buildDir))
        {
            string name = Path.GetFileName(sub);
            if (name.Contains("DoNotShip") || name.Contains("DontShipIt"))
            {
                try { Directory.Delete(sub, true); } catch { }
            }
        }
    }
}
