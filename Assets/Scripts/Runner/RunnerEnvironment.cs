using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 海洋世界氛围管理器：配置渐变晴空、海天一色雾效、柔和暖阳光照、
/// 随玩家无痕延展的动态波光海面、低多边形漂浮云朵与盘旋海鸥。
/// </summary>
public class RunnerEnvironment : MonoBehaviour
{
    public static RunnerEnvironment Instance { get; private set; }

    Transform player;
    Transform oceanPlane;
    readonly List<CloudEntry> clouds = new List<CloudEntry>();
    readonly List<SeagullEntry> seagulls = new List<SeagullEntry>();

    const float OceanGridStep = 6f;

    struct CloudEntry
    {
        public Transform tr;
        public float baseX;
        public float baseY;
        public float offsetZ;
        public float driftSpeed;
    }

    struct SeagullEntry
    {
        public Transform root;
        public Transform leftWing;
        public Transform rightWing;
        public float side;
        public float height;
        public float offsetZ;
        public float speed;
        public float phase;
    }

    public static RunnerEnvironment EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("RunnerEnvironment");
        return go.AddComponent<RunnerEnvironment>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        if (RunnerController.Instance != null)
            player = RunnerController.Instance.transform;

        SetupSkyAndLighting();
        BuildOceanSurface();
        BuildClouds();
        BuildSeagulls();
    }

    void Update()
    {
        float pz = player != null ? player.position.z : 0f;

        // 1) 动态海面按网格步长吸附玩家 Z 轴，避免顶点波纹抖动
        if (oceanPlane != null)
        {
            float snappedZ = Mathf.Floor(pz / OceanGridStep) * OceanGridStep + 56f;
            oceanPlane.position = new Vector3(0f, -1.25f, snappedZ);
        }

        // 2) 云朵带视差缓慢循环
        for (int i = 0; i < clouds.Count; i++)
        {
            var c = clouds[i];
            if (c.tr == null) continue;
            c.offsetZ -= c.driftSpeed * Time.deltaTime;
            if (c.offsetZ < -30f) c.offsetZ += 210f;
            float bob = Mathf.Sin(Time.time * 0.4f + i) * 0.6f;
            c.tr.position = new Vector3(c.baseX, c.baseY + bob, pz + c.offsetZ);
            clouds[i] = c;
        }

        // 3) 海鸥轻盈滑翔与振翅
        for (int i = 0; i < seagulls.Count; i++)
        {
            var g = seagulls[i];
            if (g.root == null) continue;
            g.offsetZ -= g.speed * Time.deltaTime;
            if (g.offsetZ < -20f) g.offsetZ += 160f;

            float t = Time.time;
            float swayX = Mathf.Sin(t * 0.65f + g.phase) * 4.5f;
            float swayY = Mathf.Cos(t * 0.9f + g.phase) * 0.8f;
            g.root.position = new Vector3(g.side * 16f + swayX, g.height + swayY, pz + g.offsetZ);
            g.root.rotation = Quaternion.Euler(0f, 180f + Mathf.Cos(t * 0.65f + g.phase) * 14f, Mathf.Sin(t * 0.65f + g.phase) * 8f);

            float flap = Mathf.Sin(t * 6.5f + g.phase) * 26f;
            if (g.leftWing != null) g.leftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
            if (g.rightWing != null) g.rightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
            seagulls[i] = g;
        }
    }

    void SetupSkyAndLighting()
    {
        // 渐变海滨天空盒
        Shader skySh = Shader.Find("Runner/OceanSky");
        if (skySh != null)
        {
            var skyMat = new Material(skySh);
            skyMat.SetColor("_TopColor", new Color(0.11f, 0.46f, 0.86f));
            skyMat.SetColor("_MidColor", new Color(0.42f, 0.77f, 0.98f));
            skyMat.SetColor("_HorizonColor", new Color(0.84f, 0.95f, 1.0f));
            skyMat.SetColor("_BottomColor", new Color(0.08f, 0.36f, 0.66f));
            skyMat.SetColor("_SunColor", new Color(1.0f, 0.96f, 0.82f));
            skyMat.SetVector("_SunDir", new Vector4(0.28f, 0.40f, 0.87f, 0f));
            RenderSettings.skybox = skyMat;
        }

        // 海天一色远景线性雾
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.77f, 0.92f, 0.99f);
        RenderSettings.fogStartDistance = 58f;
        RenderSettings.fogEndDistance = 152f;

        // 三色环境光：通透冷蓝投影 + 明亮晴空漫反射
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.58f, 0.80f, 0.98f);
        RenderSettings.ambientEquatorColor = new Color(0.76f, 0.89f, 0.96f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.56f, 0.74f);

        // 调整主平行光为清澈暖阳光
        var lights = FindObjectsOfType<Light>();
        Light sun = null;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional) { sun = lights[i]; break; }
        }
        if (sun != null)
        {
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.05f;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(42f, -24f, 0f);
        }

        DynamicGI.UpdateEnvironment();
    }

    void BuildOceanSurface()
    {
        var go = new GameObject("StylizedOcean");
        go.transform.SetParent(transform, false);
        oceanPlane = go.transform;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = BuildGridMesh(46, 46, OceanGridStep * 46f, OceanGridStep * 46f);

        var mr = go.AddComponent<MeshRenderer>();
        Shader waterSh = Shader.Find("Runner/StylizedOcean");
        Material waterMat;
        if (waterSh != null)
        {
            waterMat = new Material(waterSh);
            waterMat.SetColor("_ShallowColor", new Color(0.15f, 0.73f, 0.92f));
            waterMat.SetColor("_DeepColor", new Color(0.05f, 0.34f, 0.66f));
            waterMat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f));
            waterMat.SetFloat("_PierHalfWidth", 5.3f);
        }
        else
        {
            waterMat = new Material(Shader.Find("Standard"));
            waterMat.color = new Color(0.10f, 0.56f, 0.84f);
            waterMat.SetFloat("_Glossiness", 0.85f);
        }
        mr.sharedMaterial = waterMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void BuildClouds()
    {
        var cloudMat = new Material(Shader.Find("Standard"));
        cloudMat.color = new Color(0.97f, 0.99f, 1.0f);
        cloudMat.SetFloat("_Glossiness", 0.08f);
        cloudMat.EnableKeyword("_EMISSION");
        cloudMat.SetColor("_EmissionColor", new Color(0.32f, 0.36f, 0.42f));

        for (int i = 0; i < 14; i++)
        {
            var root = new GameObject("Cloud_" + i);
            root.transform.SetParent(transform, false);

            int puffs = Random.Range(3, 5);
            for (int p = 0; p < puffs; p++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(puff.GetComponent<Collider>());
                puff.transform.SetParent(root.transform, false);
                puff.transform.localPosition = new Vector3((p - puffs * 0.5f) * 3.1f, Random.Range(-0.4f, 0.9f), Random.Range(-1.2f, 1.2f));
                float s = Random.Range(2.8f, 5.4f);
                puff.transform.localScale = new Vector3(s * 1.35f, s * 0.65f, s * 0.9f);
                var mr = puff.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            float side = (i % 2 == 0) ? -1f : 1f;
            float x = side * Random.Range(14f, 65f);
            if (i % 4 == 0) x = Random.Range(-18f, 18f);

            clouds.Add(new CloudEntry
            {
                tr = root.transform,
                baseX = x,
                baseY = Random.Range(18f, 34f),
                offsetZ = Random.Range(0f, 200f),
                driftSpeed = Random.Range(1.5f, 3.8f)
            });
        }
    }

    void BuildSeagulls()
    {
        var gullMat = new Material(Shader.Find("Standard"));
        gullMat.color = new Color(0.98f, 0.99f, 1f);
        gullMat.EnableKeyword("_EMISSION");
        gullMat.SetColor("_EmissionColor", new Color(0.28f, 0.30f, 0.34f));

        for (int i = 0; i < 6; i++)
        {
            var root = new GameObject("Seagull_" + i);
            root.transform.SetParent(transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.22f, 0.42f, 0.22f);
            body.GetComponent<MeshRenderer>().sharedMaterial = gullMat;

            var lwPivot = new GameObject("LW").transform;
            lwPivot.SetParent(root.transform, false);
            var lw = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(lw.GetComponent<Collider>());
            lw.transform.SetParent(lwPivot, false);
            lw.transform.localPosition = new Vector3(-0.62f, 0f, 0f);
            lw.transform.localScale = new Vector3(1.25f, 0.06f, 0.32f);
            lw.GetComponent<MeshRenderer>().sharedMaterial = gullMat;

            var rwPivot = new GameObject("RW").transform;
            rwPivot.SetParent(root.transform, false);
            var rw = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(rw.GetComponent<Collider>());
            rw.transform.SetParent(rwPivot, false);
            rw.transform.localPosition = new Vector3(0.62f, 0f, 0f);
            rw.transform.localScale = new Vector3(1.25f, 0.06f, 0.32f);
            rw.GetComponent<MeshRenderer>().sharedMaterial = gullMat;

            seagulls.Add(new SeagullEntry
            {
                root = root.transform,
                leftWing = lwPivot,
                rightWing = rwPivot,
                side = (i % 2 == 0) ? -1f : 1f,
                height = Random.Range(7.5f, 15f),
                offsetZ = Random.Range(10f, 145f),
                speed = Random.Range(4.5f, 8.5f),
                phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }
    }

    static Mesh BuildGridMesh(int segX, int segZ, float width, float length)
    {
        var mesh = new Mesh { name = "OceanGrid" };
        int vx = segX + 1;
        int vz = segZ + 1;
        var verts = new Vector3[vx * vz];
        var uvs = new Vector2[vx * vz];
        var tris = new int[segX * segZ * 6];

        float halfW = width * 0.5f;
        float halfL = length * 0.5f;

        for (int z = 0; z < vz; z++)
        {
            for (int x = 0; x < vx; x++)
            {
                int idx = z * vx + x;
                float u = (float)x / segX;
                float v = (float)z / segZ;
                verts[idx] = new Vector3(u * width - halfW, 0f, v * length - halfL);
                uvs[idx] = new Vector2(u, v);
            }
        }

        int ti = 0;
        for (int z = 0; z < segZ; z++)
        {
            for (int x = 0; x < segX; x++)
            {
                int a = z * vx + x;
                int b = a + vx;
                int c = a + 1;
                int d = b + 1;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = c; tris[ti++] = b; tris[ti++] = d;
            }
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
