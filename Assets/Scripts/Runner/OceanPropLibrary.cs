using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 统一加载与缓存 Assets/Resources/OceanProps 下的 Kenney CC0 3D 模型与贴图材质。
/// 自动兜底绑定对应 colormap 贴图并清理装饰模型自带的多余碰撞体，确保场景精美且物理零干扰。
/// </summary>
public static class OceanPropLibrary
{
    static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    static Material pirateMat;
    static Material watercraftMat;
    static bool initialized;

    public static void Init()
    {
        if (initialized) return;
        initialized = true;
        pirateMat = BuildAtlasMaterial("OceanProps/Pirate/Textures/colormap", "PirateAtlasMat");
        watercraftMat = BuildAtlasMaterial("OceanProps/Watercraft/Textures/colormap", "WatercraftAtlasMat");
    }

    static Material BuildAtlasMaterial(string texPath, string matName)
    {
        var tex = Resources.Load<Texture2D>(texPath);
        if (tex == null) return null;
        var m = new Material(Shader.Find("Standard")) { name = matName, mainTexture = tex, color = Color.white };
        m.SetFloat("_Glossiness", 0.22f);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    public static GameObject Load(string relativePath)
    {
        Init();
        if (prefabCache.TryGetValue(relativePath, out var cached)) return cached;
        var loaded = Resources.Load<GameObject>("OceanProps/" + relativePath);
        prefabCache[relativePath] = loaded;
        return loaded;
    }

    /// <summary>
    /// 实例化一个 3D 场景模型（例如 "Pirate/palm-detailed-bend" 或 "Watercraft/boat-sail-a"）。
    /// 如果模型未找到返回 null，调用方可无缝回退到基础几何体。
    /// </summary>
    public static GameObject Spawn(string relativePath, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, bool stripColliders = true)
    {
        var prefab = Load(relativePath);
        if (prefab == null) return null;

        var inst = Object.Instantiate(prefab, parent);
        inst.name = prefab.name;
        inst.transform.localPosition = localPos;
        inst.transform.localEulerAngles = localEuler;
        inst.transform.localScale = localScale;

        if (stripColliders)
        {
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                Object.Destroy(col);
        }

        // 确保所有渲染器都正确绑定了所属素材包的 colormap 贴图，避免导入差异导致白模
        Material fallback = relativePath.StartsWith("Watercraft/") ? watercraftMat : pirateMat;
        if (fallback != null)
        {
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                bool needsFix = mats == null || mats.Length == 0;
                if (!needsFix)
                {
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || mats[i].mainTexture == null) { needsFix = true; break; }
                    }
                }
                if (needsFix)
                {
                    mr.sharedMaterial = fallback;
                }
            }
        }

        return inst;
    }

    public static GameObject SpawnRandom(string[] paths, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        if (paths == null || paths.Length == 0) return null;
        string pick = paths[Random.Range(0, paths.Length)];
        return Spawn(pick, parent, localPos, localEuler, localScale);
    }

    /// <summary>
    /// 按等比缩放将 3D 模型严格约束在 maxSize 包围盒内，并自动水平居中、底部严格贴合 bottomY。
    /// 彻底避免不同素材包模型原始尺寸不一致导致的超车道、穿模或悬空。
    /// </summary>
    public static void FitToBounds(GameObject go, Vector3 maxSize, float bottomY = 0f)
    {
        if (go == null) return;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends == null || rends.Length == 0) return;

        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

        Vector3 sz = b.size;
        if (sz.x < 0.001f || sz.y < 0.001f || sz.z < 0.001f) return;

        float sx = maxSize.x / sz.x;
        float sy = maxSize.y / sz.y;
        float szRatio = maxSize.z / sz.z;
        float uniform = Mathf.Min(sx, Mathf.Min(sy, szRatio));

        go.transform.localScale *= uniform;

        // 缩放后重新计算包围盒并贴地居中
        b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

        Transform parent = go.transform.parent;
        Vector3 worldCenter = b.center;
        Vector3 worldBottom = new Vector3(worldCenter.x, b.min.y, worldCenter.z);
        Vector3 targetWorld = parent != null ? parent.TransformPoint(new Vector3(0f, bottomY, 0f)) : new Vector3(0f, bottomY, 0f);
        go.transform.position += (targetWorld - worldBottom);
    }
}

/// <summary>让海面上的游艇、帆船或远海大船缓慢巡航并随浪轻柔摇摆，让场景真正活起来。</summary>
public class OceanBoatCruise : MonoBehaviour
{
    public float cruiseSpeed = 2.4f;
    public float bobAmp = 0.16f;
    public float rollAmp = 4.5f;

    Vector3 baseLocalPos;
    float phase;
    float baseYaw;

    void Start()
    {
        baseLocalPos = transform.localPosition;
        baseYaw = transform.localEulerAngles.y;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        float t = Time.time * 1.9f + phase;
        baseLocalPos += transform.forward * (cruiseSpeed * Time.deltaTime);
        transform.localPosition = baseLocalPos + Vector3.up * (Mathf.Sin(t) * bobAmp);
        transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * (rollAmp * 0.5f), baseYaw, Mathf.Cos(t * 0.85f) * rollAmp);
    }
}
