using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 海滨水晶栈道生成器：每段 28 米，前方无缝续接、身后回收。
/// 采用节奏化关卡模板（Pattern System）+ 难度渐进曲线，保证每段都有明确可通路径与路线引导珍珠，
/// 并搭配通透海滨护栏、程序化纹理、珊瑚礁/小岛/灯塔/浮标等丰富海景。
/// </summary>
public class TrackManager : MonoBehaviour
{
    public float chunkLength = 28f;
    public int chunksAhead = 6;
    public float roadWidth = 10.4f;

    readonly List<GameObject> chunks = new List<GameObject>();
    float nextZ;
    int chunkIndex;
    int lastPattern = -1;
    int chunksSincePowerup;
    bool shownArchTip;
    Transform player;
    Transform continuousGround;

    static Material matRoad, matDeckTrim, matStripe, matRailWhite, matRailBlue, matLampGlow;
    static Material matIceCrystal, matIceDark, matBarrierCoral, matArchBeam, matRiceWhite, matBowlBlue, matBowlRim, matSesame;
    static Material matShieldItem, matMagnetItem, matBoostPad;
    static Material matSand, matIslandGreen, matLighthouseRed, matLighthouseLight;
    static Mesh sphereMesh, cylinderMesh;

    static readonly string[] PalmModels = { "Pirate/palm-detailed-bend", "Pirate/palm-detailed-straight", "Pirate/palm-bend" };
    static readonly string[] RockModels = { "Pirate/rocks-a", "Pirate/rocks-b", "Pirate/rocks-c" };
    static readonly string[] SandRockModels = { "Pirate/rocks-sand-a", "Pirate/rocks-sand-b", "Pirate/rocks-sand-c" };
    static readonly string[] FoliageModels = { "Pirate/grass-patch", "Pirate/grass-plant", "Pirate/patch-sand-foliage", "Pirate/patch-grass-foliage" };
    static readonly string[] TowerModels = { "Pirate/tower-complete-large", "Pirate/tower-complete-small", "Pirate/tower-watch" };
    static readonly string[] FlagModels = { "Pirate/flag-pennant", "Pirate/flag-high-pennant", "Pirate/flag-high" };
    static readonly string[] BuoyModels = { "Watercraft/buoy", "Watercraft/buoy-flag" };
    static readonly string[] SmallBoatModels = {
        "Watercraft/boat-sail-a", "Watercraft/boat-sail-b",
        "Watercraft/boat-fishing-small", "Watercraft/boat-speed-a",
        "Watercraft/boat-speed-b", "Watercraft/boat-house-a",
        "Watercraft/boat-house-b", "Watercraft/boat-tug-a"
    };
    static readonly string[] BigShipModels = {
        "Pirate/ship-medium", "Pirate/ship-large",
        "Watercraft/ship-ocean-liner-small", "Pirate/ship-wreck"
    };
    static readonly string[] CargoObstacleModels = { "Watercraft/cargo-pile-a", "Watercraft/cargo-pile-b" };

    void Start()
    {
        // 自动升级旧场景保存的 24m 参数，让节奏段落空间更舒展
        if (chunkLength < 26f) chunkLength = 28f;
        if (chunksAhead < 6) chunksAhead = 6;
        if (roadWidth < 10.2f) roadWidth = 10.4f;

        player = RunnerController.Instance != null ? RunnerController.Instance.transform : null;
        OceanPropLibrary.Init();
        BuildMaterials();
        CreateContinuousGround();

        nextZ = -chunkLength;
        chunkIndex = 0;
        for (int i = 0; i < chunksAhead + 1; i++) SpawnChunk();
    }

    void Update()
    {
        if (player == null) return;

        // 无缝物理地面实时跟随玩家 Z 轴，彻底消灭分段跑道接缝处的卡脚现象
        if (continuousGround != null)
        {
            continuousGround.position = new Vector3(0f, -0.5f, player.position.z + 40f);
        }

        while (nextZ < player.position.z + chunksAhead * chunkLength)
            SpawnChunk();

        for (int i = chunks.Count - 1; i >= 0; i--)
        {
            if (chunks[i] == null) { chunks.RemoveAt(i); continue; }
            if (chunks[i].transform.position.z + chunkLength < player.position.z - 34f)
            {
                Destroy(chunks[i]);
                chunks.RemoveAt(i);
            }
        }

        // 首次接近海浪拱门时给出温馨滑铲提示
        if (!shownArchTip && player.position.z > 40f && RunnerController.Instance != null
            && RunnerController.Instance.State == RunnerController.GameState.Playing)
        {
            shownArchTip = true;
            RunnerHUD.ShowToast("提示：遇到海浪拱门？按 S / ↓ 滑铲钻过去！", 3.0f);
        }
    }

    void SpawnChunk()
    {
        var root = new GameObject("Chunk_" + chunkIndex.ToString("000"));
        root.transform.position = new Vector3(0f, 0f, nextZ);

        BuildPierRoad(root.transform);
        BuildPierRailings(root.transform);
        BuildOceanScenery(root.transform, chunkIndex);

        // chunkIndex == 0 在玩家身后；chunkIndex == 1 是起跑段（含起跑拱门）
        if (chunkIndex == 1)
        {
            BuildStartGate(root.transform, 10f);
            SpawnCoinLine(root.transform, 1, 13f, 5, 1.9f, 0.95f);
        }
        else if (chunkIndex == 2)
        {
            // 教学段 1：中道矮栏 + 抛物线珍珠引导跳跃
            SpawnLowBarrier(root.transform, 1, 12f);
            SpawnCoinJumpArc(root.transform, 1, 12f);
        }
        else if (chunkIndex == 3)
        {
            // 教学段 2：中道海浪拱门 + 贴地珍珠引导滑铲
            SpawnOverheadArch(root.transform, 1, 13f);
            SpawnCoinLine(root.transform, 1, 8.5f, 6, 1.8f, 0.50f);
        }
        else if (chunkIndex >= 4)
        {
            BuildPatternGameplay(root.transform, chunkIndex);
        }

        chunks.Add(root);
        nextZ += chunkLength;
        chunkIndex++;
    }

    void CreateContinuousGround()
    {
        var go = new GameObject("ContinuousGroundCollider");
        go.layer = 0;
        go.transform.position = new Vector3(0f, -0.5f, 40f);
        var bc = go.AddComponent<BoxCollider>();
        bc.size = new Vector3(roadWidth + 4f, 1.0f, 260f);
        bc.material = new PhysicMaterial("GroundZeroFriction")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicMaterialCombine.Minimum,
            bounceCombine = PhysicMaterialCombine.Minimum
        };
        continuousGround = go.transform;
    }

    // ==================== 1. 栈道与海滨护栏 ====================

    void BuildPierRoad(Transform parent)
    {
        // 主栈道桥面仅作视觉渲染（物理地面由单一无缝 ContinuousGroundCollider 承担，永不卡接缝）
        var road = Box(parent, "Road", new Vector3(0f, -0.22f, chunkLength * 0.5f),
            new Vector3(roadWidth, 0.44f, chunkLength), matRoad, false);
        road.layer = 0;

        // 桥面下方深蓝色海滨支撑梁（视觉更厚实有质感）
        Box(parent, "DeckUnder", new Vector3(0f, -0.75f, chunkLength * 0.5f),
            new Vector3(roadWidth - 0.5f, 0.65f, chunkLength), matDeckTrim, false);

        // 延伸入海的桥墩立柱
        for (float z = 4f; z < chunkLength; z += 14f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Cylinder(parent, "PierPiling", new Vector3(s * 4.4f, -1.6f, z),
                    new Vector3(0.55f, 1.4f, 0.55f), matDeckTrim, false);
            }
        }

        // 左右两侧白色镶边路肩
        for (int s = -1; s <= 1; s += 2)
        {
            Box(parent, "Curb", new Vector3(s * (roadWidth * 0.5f - 0.25f), 0.04f, chunkLength * 0.5f),
                new Vector3(0.42f, 0.10f, chunkLength), matRailWhite, false);
        }

        // 间断虚线车道分隔线（带来爽快的速度节拍感）
        for (float z = 2f; z < chunkLength; z += 4.66f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Box(parent, "LaneDash", new Vector3(s * 1.5f, 0.008f, z),
                    new Vector3(0.13f, 0.016f, 2.3f), matStripe, false);
            }
        }
    }

    void BuildPierRailings(Transform parent)
    {
        float railX = roadWidth * 0.5f + 0.08f;

        for (int s = -1; s <= 1; s += 2)
        {
            // 上下两道通透横向海滨扶手（视野完全开放，能看到两边大海！）
            Box(parent, "TopRail", new Vector3(s * railX, 0.96f, chunkLength * 0.5f),
                new Vector3(0.14f, 0.10f, chunkLength), matRailWhite, false);
            Box(parent, "MidRail", new Vector3(s * railX, 0.52f, chunkLength * 0.5f),
                new Vector3(0.10f, 0.08f, chunkLength), matRailBlue, false);

            // 每隔 7 米一根白色灯柱 + 顶部柔光海蓝球灯
            for (float z = 3.5f; z < chunkLength; z += 7f)
            {
                Box(parent, "RailPost", new Vector3(s * railX, 0.56f, z),
                    new Vector3(0.22f, 1.12f, 0.22f), matRailWhite, false);

                if (Mathf.FloorToInt(z) % 14 == 3)
                {
                    // 发光海灯柱
                    Box(parent, "LampStem", new Vector3(s * (railX + 0.06f), 1.48f, z),
                        new Vector3(0.12f, 0.78f, 0.12f), matRailWhite, false);
                    Sphere(parent, "LampOrb", new Vector3(s * (railX + 0.06f), 1.98f, z),
                        Vector3.one * 0.34f, matLampGlow, false);
                }
                else if (Random.value < 0.35f)
                {
                    // 精致海滨彩旗装点护栏外侧
                    OceanPropLibrary.SpawnRandom(FlagModels, parent,
                        new Vector3(s * (railX + 0.32f), 0.10f, z),
                        new Vector3(0f, s > 0 ? 15f : 165f, 0f), Vector3.one * 1.15f);
                }
            }

            // 偶尔在栈道外侧伸出精致的 3D 小码头露台（带木桶/宝箱/系泊小船）
            if (Random.value < 0.38f)
            {
                float dz = Random.Range(7f, chunkLength - 7f);
                float dx = s * (railX + 1.85f);
                var dock = OceanPropLibrary.Spawn("Pirate/structure-platform-dock", parent,
                    new Vector3(dx, -0.55f, dz), new Vector3(0f, s > 0 ? 90f : -90f, 0f), Vector3.one * 1.45f);
                if (dock != null)
                {
                    OceanPropLibrary.Spawn("Pirate/barrel", parent,
                        new Vector3(dx + s * 0.35f, 0.0f, dz - 0.8f), new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * 1.1f);
                    OceanPropLibrary.Spawn(Random.value < 0.5f ? "Pirate/chest" : "Pirate/crate-bottles", parent,
                        new Vector3(dx + s * 0.25f, 0.0f, dz + 0.85f), new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * 1.05f);
                    if (Random.value < 0.55f)
                    {
                        var rowBoat = OceanPropLibrary.Spawn("Pirate/boat-row-small", parent,
                            new Vector3(dx + s * 2.4f, -1.08f, dz), new Vector3(0f, Random.Range(-25f, 25f), 0f), Vector3.one * 1.45f);
                        if (rowBoat != null) rowBoat.AddComponent<OceanBobber>();
                    }
                }
            }
        }
    }

    void BuildStartGate(Transform parent, float z)
    {
        // 精致 3D 海滨起跑拱门 + 两侧彩旗 + 椰子树 + 宝箱木桶迎宾小景
        var gate = OceanPropLibrary.Spawn("Watercraft/gate-finish", parent,
            new Vector3(0f, 0f, z), Vector3.zero, new Vector3(2.85f, 2.35f, 2.2f));
        if (gate == null)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Box(parent, "StartPillar", new Vector3(s * 5.05f, 2.4f, z),
                    new Vector3(0.48f, 4.8f, 0.48f), matRailWhite, false);
                Sphere(parent, "StartOrb", new Vector3(s * 5.05f, 4.95f, z),
                    Vector3.one * 0.65f, matLampGlow, false);
            }
            Box(parent, "StartTopBar", new Vector3(0f, 4.45f, z),
                new Vector3(10.6f, 0.45f, 0.42f), matRailBlue, false);
        }

        for (int s = -1; s <= 1; s += 2)
        {
            OceanPropLibrary.Spawn("Pirate/flag-high-pennant", parent,
                new Vector3(s * 5.65f, 0.05f, z - 0.5f), new Vector3(0f, s > 0 ? -25f : 205f, 0f), Vector3.one * 1.65f);
            // 椰子树朝外海方向弯曲，不遮挡赛道边缘视野
            OceanPropLibrary.Spawn("Pirate/palm-detailed-bend", parent,
                new Vector3(s * 8.4f, -1.1f, z + 1.2f), new Vector3(0f, s > 0 ? 90f : -90f, 0f), Vector3.one * 2.0f);
            OceanPropLibrary.Spawn("Pirate/barrel", parent,
                new Vector3(s * 5.8f, -0.05f, z + 1.4f), Vector3.zero, Vector3.one * 1.2f);
        }
    }

    // ==================== 2. 两侧海景生态装饰（精选 3D 模型） ====================

    void BuildOceanScenery(Transform parent, int idx)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            // 近景：3D 摇摆浮标 / 巡航游艇帆船 / 海面礁石
            for (int k = 0; k < 2; k++)
            {
                float z = Random.Range(3f, chunkLength - 3f);
                float roll = Random.value;
                if (roll < 0.36f)
                {
                    float x = s * Random.Range(9.2f, 16.5f);
                    BuildBuoy(parent, new Vector3(x, -1.05f, z));
                }
                else if (roll < 0.72f)
                {
                    float x = s * Random.Range(11.5f, 24.0f);
                    BuildCruisingBoat(parent, new Vector3(x, -1.12f, z), s);
                }
                else
                {
                    float x = s * Random.Range(10.5f, 22.0f);
                    BuildSeaRock(parent, new Vector3(x, -1.25f, z), Random.Range(1.4f, 2.6f));
                }
            }

            // 中远景：精致 3D 热带椰林小岛 + 港口塔楼/凉亭
            if (Random.value < 0.78f)
            {
                float x = s * Random.Range(24f, 48f);
                float z = Random.Range(4f, chunkLength - 4f);
                bool withTower = (idx % 3 == 0 && s == 1) || (idx % 4 == 2 && s == -1);
                BuildMiniIsland(parent, new Vector3(x, -1.30f, z), withTower);
            }

            // 远海大船地标（偶尔缓缓航过或沉船礁）
            if (idx % 3 == (s > 0 ? 1 : 2) && Random.value < 0.65f)
            {
                float x = s * Random.Range(34f, 58f);
                float z = Random.Range(6f, chunkLength - 6f);
                var ship = OceanPropLibrary.SpawnRandom(BigShipModels, parent,
                    new Vector3(x, -1.18f, z),
                    new Vector3(0f, Random.value < 0.5f ? 0f : 180f, 0f),
                    Vector3.one * Random.Range(2.2f, 3.0f));
                if (ship != null)
                {
                    if (!ship.name.Contains("wreck"))
                    {
                        var cruise = ship.AddComponent<OceanBoatCruise>();
                        cruise.cruiseSpeed = Random.Range(1.4f, 2.8f);
                        cruise.bobAmp = 0.22f;
                        cruise.rollAmp = 3.2f;
                    }
                    else
                    {
                        ship.transform.localPosition += Vector3.down * 0.25f;
                        ship.transform.localRotation = Quaternion.Euler(8f, Random.Range(0f, 360f), 14f);
                    }
                }
            }
        }
    }

    void BuildSeaRock(Transform parent, Vector3 pos, float scale)
    {
        var rock = OceanPropLibrary.SpawnRandom(RockModels, parent, pos,
            new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * scale);
        if (rock == null)
        {
            BuildCrystalReef(parent, pos, scale * 0.6f);
            return;
        }

        // 部分礁石上长一株小椰树或立一根小海旗，增添层次感
        if (Random.value < 0.35f)
        {
            OceanPropLibrary.SpawnRandom(PalmModels, parent, pos + new Vector3(0f, scale * 0.45f, 0f),
                new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * (scale * 0.75f));
        }
    }

    void BuildCruisingBoat(Transform parent, Vector3 pos, int side)
    {
        float yaw = Random.value < 0.65f ? Random.Range(-15f, 15f) : Random.Range(165f, 195f);
        var boat = OceanPropLibrary.SpawnRandom(SmallBoatModels, parent, pos,
            new Vector3(0f, yaw, 0f), Vector3.one * Random.Range(1.45f, 2.05f));
        if (boat == null) return;

        var cruise = boat.AddComponent<OceanBoatCruise>();
        cruise.cruiseSpeed = Random.Range(1.6f, 3.6f);
        cruise.bobAmp = 0.16f;
        cruise.rollAmp = 5.0f;
    }

    void BuildCrystalReef(Transform parent, Vector3 pos, float scale)
    {
        var root = new GameObject("CrystalReef");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;

        int spikes = Random.Range(2, 4);
        for (int i = 0; i < spikes; i++)
        {
            float h = Random.Range(2.2f, 5.2f) * scale;
            float w = Random.Range(0.9f, 1.8f) * scale;
            var sp = Box(root.transform, "Spike",
                new Vector3(Random.Range(-1.1f, 1.1f) * scale, h * 0.42f, Random.Range(-1.1f, 1.1f) * scale),
                new Vector3(w, h, w), i == 0 ? matIceCrystal : matIceDark, false);
            sp.transform.localRotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0f, 90f), Random.Range(-14f, 14f));
        }
    }

    void BuildBuoy(Transform parent, Vector3 pos)
    {
        var buoy3D = OceanPropLibrary.SpawnRandom(BuoyModels, parent, pos,
            new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * 1.55f);
        if (buoy3D != null)
        {
            buoy3D.AddComponent<OceanBobber>();
            return;
        }

        var root = new GameObject("Buoy");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        root.AddComponent<OceanBobber>();

        Sphere(root.transform, "BuoyBase", Vector3.zero, new Vector3(1.1f, 0.85f, 1.1f), matLighthouseRed, false);
        Cylinder(root.transform, "BuoyPole", new Vector3(0f, 0.85f, 0f), new Vector3(0.14f, 0.7f, 0.14f), matRailWhite, false);
        Sphere(root.transform, "BuoyLight", new Vector3(0f, 1.6f, 0f), Vector3.one * 0.30f, matLighthouseLight, false);
    }

    void BuildMiniIsland(Transform parent, Vector3 pos, bool withTower)
    {
        var root = new GameObject("MiniIsland");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;

        float r = Random.Range(6.2f, 10.5f);
        Sphere(root.transform, "SandMound", new Vector3(0f, -0.35f, 0f), new Vector3(r * 2.1f, r * 0.48f, r * 1.9f), matSand, false);
        Sphere(root.transform, "GrassTop", new Vector3(0f, r * 0.08f, 0f), new Vector3(r * 1.45f, r * 0.30f, r * 1.35f), matIslandGreen, false);

        // 岛屿边缘点缀 3D 沙礁石与植被
        for (int i = 0; i < 2; i++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = r * Random.Range(0.45f, 0.75f);
            OceanPropLibrary.SpawnRandom(SandRockModels, root.transform,
                new Vector3(Mathf.Cos(ang) * dist, 0.35f, Mathf.Sin(ang) * dist),
                new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(1.8f, 2.8f));
        }

        if (withTower)
        {
            // 精致 3D 海滨石塔/瞭望塔
            var tower = OceanPropLibrary.SpawnRandom(TowerModels, root.transform,
                new Vector3(0f, 0.95f, 0f), new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * 2.65f);
            if (tower != null)
            {
                // 塔顶添一颗暖金航标灯球
                Sphere(root.transform, "TowerBeacon", new Vector3(0f, 8.2f, 0f), Vector3.one * 0.95f, matLighthouseLight, false);
            }
            else
            {
                Cylinder(root.transform, "LH_Base", new Vector3(0f, 2.4f, 0f), new Vector3(2.2f, 2.2f, 2.2f), matRailWhite, false);
                Sphere(root.transform, "LH_Lamp", new Vector3(0f, 5.2f, 0f), Vector3.one * 1.35f, matLighthouseLight, false);
            }
        }
        else if (Random.value < 0.45f)
        {
            // 海滨木凉亭 + 宝箱小景
            OceanPropLibrary.Spawn("Pirate/structure-roof", root.transform,
                new Vector3(0f, 1.0f, 0f), new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one * 2.0f);
        }

        // 岛上错落种 2~4 株精细 3D 椰子树 + 热带草丛
        int palms = Random.Range(2, 5);
        for (int t = 0; t < palms; t++)
        {
            float ang = (t / (float)palms) * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
            float dist = r * Random.Range(0.28f, 0.56f);
            OceanPropLibrary.SpawnRandom(PalmModels, root.transform,
                new Vector3(Mathf.Cos(ang) * dist, 0.85f, Mathf.Sin(ang) * dist),
                new Vector3(0f, Random.Range(0f, 360f), 0f),
                Vector3.one * Random.Range(1.8f, 2.75f));

            OceanPropLibrary.SpawnRandom(FoliageModels, root.transform,
                new Vector3(Mathf.Cos(ang + 0.5f) * (dist * 0.8f), 0.95f, Mathf.Sin(ang + 0.5f) * (dist * 0.8f)),
                new Vector3(0f, Random.Range(0f, 360f), 0f),
                Vector3.one * Random.Range(1.4f, 2.2f));
        }
    }

    // ==================== 3. 节奏化关卡模板系统（合理间距、严格可通） ====================

    void BuildPatternGameplay(Transform parent, int idx)
    {
        float difficulty = Mathf.Clamp01((idx - 3) / 22f);
        int maxPattern = difficulty < 0.30f ? 6 : (difficulty < 0.65f ? 8 : 10);

        int pat;
        int guard = 0;
        do
        {
            pat = Random.Range(0, maxPattern);
            guard++;
        } while (pat == lastPattern && guard < 6);
        lastPattern = pat;

        chunksSincePowerup++;
        bool spawnPowerup = chunksSincePowerup >= 4 && Random.value < 0.58f;
        if (spawnPowerup) chunksSincePowerup = 0;

        int safeLane = 1;
        float powerupZ = 14f;

        switch (pat)
        {
            case 0:
            {
                // 单侧矮栏跳 + 另一侧全高柱，第三条完全空道，节奏舒展
                int jumpLane = Random.Range(0, 3);
                int pillarLane = (jumpLane + Random.Range(1, 3)) % 3;
                safeLane = 3 - jumpLane - pillarLane;

                SpawnLowBarrier(parent, jumpLane, 14f);
                SpawnCoinJumpArc(parent, jumpLane, 14f);
                SpawnIcePillar(parent, pillarLane, 14f);
                powerupZ = 14f;
                break;
            }
            case 1:
            {
                // 双侧全高柱夹一条宽敞通道（通道中可选配黄色加速带 + 珍珠）
                int openLane = Random.Range(0, 3);
                for (int l = 0; l < 3; l++)
                    if (l != openLane) SpawnIcePillar(parent, l, 14f);

                if (Random.value < 0.45f)
                {
                    SpawnBoostPad(parent, openLane, 9f);
                    SpawnCoinLine(parent, openLane, 13.5f, 6, 2.0f, 0.95f);
                }
                else
                {
                    SpawnCoinLine(parent, openLane, 8f, 7, 2.0f, 0.95f);
                }
                safeLane = openLane;
                powerupZ = 24f;
                break;
            }
            case 2:
            {
                // 海浪拱门滑铲道 + 侧道全高柱，第三条完全空道
                int archLane = Random.Range(0, 3);
                int pillarLane = (archLane + 1) % 3;
                safeLane = 3 - archLane - pillarLane;

                SpawnOverheadArch(parent, archLane, 14f);
                SpawnCoinLine(parent, archLane, 9.5f, 6, 1.8f, 0.50f);
                SpawnIcePillar(parent, pillarLane, 14f);
                powerupZ = 14f;
                break;
            }
            case 3:
            {
                // S 形舒缓换道：前段(z=8)占一侧，后段(z=21)占另一侧，间距 13m 足够从容斜切
                bool leftToRight = Random.value < 0.5f;
                int laneA = leftToRight ? 0 : 2;
                int laneB = leftToRight ? 2 : 0;
                SpawnIcePillar(parent, laneB, 8f);
                SpawnIcePillar(parent, laneA, 21f);
                SpawnCoinDiagonal(parent, laneA, laneB, 8f, 21f, 7);
                safeLane = 1;
                powerupZ = 14.5f;
                break;
            }
            case 4:
            {
                // 中道全高柱分流：左右分别放矮栏(跳)与拱门(滑)，自由二选一
                SpawnIcePillar(parent, 1, 14f);
                bool leftJump = Random.value < 0.5f;
                int jumpLane = leftJump ? 0 : 2;
                int archLane = leftJump ? 2 : 0;
                SpawnLowBarrier(parent, jumpLane, 14f);
                SpawnCoinJumpArc(parent, jumpLane, 14f);
                SpawnOverheadArch(parent, archLane, 14f);
                SpawnCoinLine(parent, archLane, 9.5f, 5, 1.8f, 0.50f);
                safeLane = jumpLane;
                powerupZ = 24f;
                break;
            }
            case 5:
            {
                // 黄色加速带冲刺奖励段：开阔安全 + 一整串珍珠
                int boostLane = Random.Range(0, 3);
                SpawnBoostPad(parent, boostLane, 8f);
                SpawnCoinLine(parent, boostLane, 12.5f, 7, 2.0f, 0.95f);
                int otherLane = (boostLane + 1) % 3;
                SpawnIcePillar(parent, otherLane, 16f);
                safeLane = 3 - boostLane - otherLane;
                powerupZ = 16f;
                break;
            }
            case 6:
            {
                // 跳 → 速降滑铲连招道（两波严格间隔 15m，旁道完全空出作保底）
                int comboLane = Random.Range(0, 3);
                int sidePillar = (comboLane + 1) % 3;
                safeLane = 3 - comboLane - sidePillar;

                SpawnLowBarrier(parent, comboLane, 7.5f);
                SpawnCoinJumpArc(parent, comboLane, 7.5f);
                SpawnOverheadArch(parent, comboLane, 22.5f);
                SpawnCoinLine(parent, comboLane, 19f, 5, 1.65f, 0.50f);
                SpawnIcePillar(parent, sidePillar, 15f);
                powerupZ = 15f;
                break;
            }
            case 7:
            {
                // 双矮栏 + 一空道（跳或走空道皆可）
                int openLane = Random.Range(0, 3);
                for (int l = 0; l < 3; l++)
                    if (l != openLane) SpawnLowBarrier(parent, l, 14f);

                int coinLane = (openLane + 1) % 3;
                SpawnCoinJumpArc(parent, coinLane, 14f);
                safeLane = openLane;
                powerupZ = 14f;
                break;
            }
            case 8:
            {
                // 双海浪拱门 + 单侧空道（滑铲吃珍珠或绕空道）
                int openLane = Random.Range(0, 3);
                for (int l = 0; l < 3; l++)
                    if (l != openLane) SpawnOverheadArch(parent, l, 14f);

                int coinLane = (openLane + 1) % 3;
                SpawnCoinLine(parent, coinLane, 9.5f, 6, 1.8f, 0.50f);
                safeLane = openLane;
                powerupZ = 14f;
                break;
            }
            default:
            {
                // 进阶节奏段：前波双侧矮栏（中道空），15m 后波单柱+单拱门（永远留 2 条活路）
                SpawnLowBarrier(parent, 0, 7.5f);
                SpawnLowBarrier(parent, 2, 7.5f);
                SpawnCoinLine(parent, 1, 6f, 5, 1.9f, 0.95f);

                int pillarLane = Random.value < 0.5f ? 0 : 2;
                SpawnIcePillar(parent, pillarLane, 22.5f);
                SpawnOverheadArch(parent, 1, 22.5f);
                safeLane = 2 - pillarLane;
                powerupZ = 22.5f;
                break;
            }
        }

        if (spawnPowerup)
        {
            var pType = Random.value < 0.52f ? RunnerPowerup.Type.Shield : RunnerPowerup.Type.Magnet;
            SpawnPowerup(parent, safeLane, powerupZ, pType);
        }
    }

    // ==================== 4. 三种高辨识度 3D 障碍物（严格贴合单车道包围盒） ====================

    /// <summary>全高海港货箱堆 / 巨型礁石障碍（严格限制在单车道宽 2.25m 内，必须左右换道绕开）。</summary>
    void SpawnIcePillar(Transform parent, int lane, float z)
    {
        float x = LaneX(lane);
        var root = new GameObject("Obstacle_IcePillar");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(x, 0f, z);
        var marker = root.AddComponent<ObstacleMarker>();
        marker.kind = ObstacleMarker.Kind.IcePillar;

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.30f, 0f);
        col.size = new Vector3(2.05f, 2.60f, 1.65f);

        GameObject visual = null;
        if (Random.value < 0.65f)
        {
            visual = OceanPropLibrary.SpawnRandom(CargoObstacleModels, root.transform,
                Vector3.zero, new Vector3(0f, Random.value < 0.5f ? 0f : 180f, 0f), Vector3.one);
            OceanPropLibrary.FitToBounds(visual, new Vector3(2.25f, 2.55f, 1.85f), 0f);
        }
        else
        {
            visual = OceanPropLibrary.SpawnRandom(RockModels, root.transform,
                Vector3.zero, new Vector3(0f, Random.Range(0f, 360f), 0f), Vector3.one);
            OceanPropLibrary.FitToBounds(visual, new Vector3(2.25f, 2.45f, 1.85f), 0f);
        }

        if (visual == null)
        {
            Box(root.transform, "Base", new Vector3(0f, 0.20f, 0f), new Vector3(2.20f, 0.40f, 1.75f), matIceDark, false);
            var main = Box(root.transform, "CrystalMain", new Vector3(0f, 1.40f, 0f), new Vector3(1.75f, 2.45f, 1.45f), matIceCrystal, false);
            main.transform.localRotation = Quaternion.Euler(0f, 8f, 2f);
        }
    }

    /// <summary>低矮海港木桶/木箱路障（严格高度 <= 0.76m，跳跃即可轻松越过）。</summary>
    void SpawnLowBarrier(Transform parent, int lane, float z)
    {
        float x = LaneX(lane);
        var root = new GameObject("Obstacle_LowBarrier");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(x, 0f, z);
        var marker = root.AddComponent<ObstacleMarker>();
        marker.kind = ObstacleMarker.Kind.LowBarrier;

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.38f, 0f);
        col.size = new Vector3(2.20f, 0.76f, 0.65f);

        var b0 = OceanPropLibrary.Spawn("Pirate/barrel", root.transform, Vector3.zero, Vector3.zero, Vector3.one);
        if (b0 != null)
        {
            OceanPropLibrary.FitToBounds(b0, new Vector3(0.70f, 0.72f, 0.70f), 0f);
            b0.transform.localPosition += new Vector3(-0.75f, 0f, 0f);

            var mid = OceanPropLibrary.Spawn(Random.value < 0.5f ? "Pirate/crate" : "Pirate/crate-bottles", root.transform, Vector3.zero, Vector3.zero, Vector3.one);
            OceanPropLibrary.FitToBounds(mid, new Vector3(0.72f, 0.72f, 0.72f), 0f);

            var b2 = OceanPropLibrary.Spawn("Pirate/barrel", root.transform, Vector3.zero, Vector3.zero, Vector3.one);
            OceanPropLibrary.FitToBounds(b2, new Vector3(0.70f, 0.72f, 0.70f), 0f);
            b2.transform.localPosition += new Vector3(0.75f, 0f, 0f);

            Box(root.transform, "WarnTop", new Vector3(0f, 0.71f, 0f), new Vector3(2.28f, 0.12f, 0.34f), matBarrierCoral, false);
        }
        else
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Box(root.transform, "Foot", new Vector3(s * 1.08f, 0.38f, 0f), new Vector3(0.22f, 0.76f, 0.50f), matRailWhite, false);
                Sphere(root.transform, "Cap", new Vector3(s * 1.08f, 0.82f, 0f), Vector3.one * 0.22f, matLighthouseLight, false);
            }
            Box(root.transform, "Bar", new Vector3(0f, 0.46f, 0f), new Vector3(2.30f, 0.38f, 0.32f), matBarrierCoral, false);
        }
    }

    /// <summary>海浪高架拱门（严格单车道宽 2.60m，底部留空 y = 0.88m，按 S 滑铲丝滑钻过）。</summary>
    void SpawnOverheadArch(Transform parent, int lane, float z)
    {
        float x = LaneX(lane);
        var root = new GameObject("Obstacle_OverheadArch");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(x, 0f, z);
        var marker = root.AddComponent<ObstacleMarker>();
        marker.kind = ObstacleMarker.Kind.OverheadArch;

        // 仅上方横梁有碰撞体，底面 y = 0.88（站立盒顶=0.96 撞到，滑铲盒顶=0.44 轻松钻过！）
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.54f, 0f);
        col.size = new Vector3(2.35f, 1.32f, 0.68f);

        // 两侧纤细白色立柱（严格约束在单车道边缘 x = ±1.22，绝不侵占相邻车道）
        for (int s = -1; s <= 1; s += 2)
        {
            Box(root.transform, "ArchPost", new Vector3(s * 1.22f, 1.30f, 0f), new Vector3(0.18f, 2.60f, 0.26f), matRailWhite, false);
            Sphere(root.transform, "ArchTopOrb", new Vector3(s * 1.22f, 2.68f, 0f), Vector3.one * 0.28f, matLighthouseLight, false);
        }

        // 清晰悬空横梁与珊瑚橙下沿（一眼识别需要滑铲）
        Box(root.transform, "ArchBeam", new Vector3(0f, 1.56f, 0f), new Vector3(2.58f, 1.18f, 0.52f), matArchBeam, false);
        Box(root.transform, "ArchTrim", new Vector3(0f, 0.94f, 0f), new Vector3(2.62f, 0.14f, 0.60f), matBarrierCoral, false);
        Sphere(root.transform, "ArchGem", new Vector3(0f, 2.34f, 0f), Vector3.one * 0.36f, matLighthouseLight, false);
    }

    // ==================== 5. 珍珠排布、道具与加速带 ====================

    void SpawnCoinLine(Transform parent, int lane, float startZ, int count, float spacing, float y)
    {
        float x = LaneX(lane);
        for (int i = 0; i < count; i++)
            SpawnCoinAt(parent, new Vector3(x, y, startZ + i * spacing));
    }

    void SpawnCoinJumpArc(Transform parent, int lane, float centerZ)
    {
        float x = LaneX(lane);
        const int count = 5;
        for (int i = 0; i < count; i++)
        {
            float t = (i / (float)(count - 1)) * 2f - 1f; // -1 .. +1
            float z = centerZ + t * 4.0f;
            float y = 0.95f + (1f - t * t) * 1.55f;       // 完美贴合跳跃抛物线
            SpawnCoinAt(parent, new Vector3(x, y, z));
        }
    }

    void SpawnCoinDiagonal(Transform parent, int laneA, int laneB, float zA, float zB, int count)
    {
        float xA = LaneX(laneA);
        float xB = LaneX(laneB);
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (float)i / (count - 1) : 0f;
            SpawnCoinAt(parent, new Vector3(Mathf.Lerp(xA, xB, t), 0.95f, Mathf.Lerp(zA, zB, t)));
        }
    }

    void SpawnCoinAt(Transform parent, Vector3 localPos)
    {
        var riceBowl = new GameObject("RiceBowl");
        riceBowl.transform.SetParent(parent, false);
        riceBowl.transform.localPosition = localPos;
        // 轻微前倾一点角度，让第三人称后方视角清楚看到冒尖的白米饭和海蓝瓷碗
        riceBowl.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        riceBowl.transform.localScale = Vector3.one * 1.18f;

        // 1) 碗底圈足
        MakeRicePart(riceBowl.transform, "BowlFoot", GetCylinderMesh(), matBowlRim,
            new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.28f, 0.045f, 0.28f));

        // 2) 海蓝青花瓷碗身（上宽下收的圆润层次）
        MakeRicePart(riceBowl.transform, "BowlLower", GetSphereMesh(), matBowlBlue,
            new Vector3(0f, -0.09f, 0f), Vector3.zero, new Vector3(0.56f, 0.34f, 0.56f));
        MakeRicePart(riceBowl.transform, "BowlUpper", GetCylinderMesh(), matBowlBlue,
            new Vector3(0f, -0.03f, 0f), Vector3.zero, new Vector3(0.62f, 0.11f, 0.62f));
        // 碗口精致白色描边
        MakeRicePart(riceBowl.transform, "BowlRim", GetCylinderMesh(), matBowlRim,
            new Vector3(0f, 0.075f, 0f), Vector3.zero, new Vector3(0.66f, 0.024f, 0.66f));

        // 3) 碗里冒尖的洁白大米饭主堆
        MakeRicePart(riceBowl.transform, "RiceMound", GetSphereMesh(), matRiceWhite,
            new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.56f, 0.38f, 0.56f));

        // 4) 表面错落鼓起的立体白米粒（颗粒饱满分明）
        Vector3[] grainOffsets =
        {
            new Vector3( 0.00f, 0.32f,  0.00f),
            new Vector3( 0.14f, 0.27f,  0.09f),
            new Vector3(-0.14f, 0.27f,  0.08f),
            new Vector3( 0.12f, 0.26f, -0.12f),
            new Vector3(-0.13f, 0.26f, -0.11f),
            new Vector3( 0.00f, 0.23f,  0.20f),
            new Vector3( 0.00f, 0.23f, -0.20f),
            new Vector3( 0.21f, 0.20f,  0.00f),
            new Vector3(-0.21f, 0.20f,  0.00f),
        };
        for (int i = 0; i < grainOffsets.Length; i++)
        {
            MakeRicePart(riceBowl.transform, "Grain_" + i, GetSphereMesh(), matRiceWhite,
                grainOffsets[i],
                new Vector3((i * 37) % 50 - 25f, (i * 63) % 180, (i * 29) % 40 - 20f),
                new Vector3(0.115f, 0.075f, 0.175f));
        }

        // 5) 顶部点缀几颗可爱小黑芝麻（一眼识别香喷喷大米饭）
        MakeRicePart(riceBowl.transform, "Sesame1", GetSphereMesh(), matSesame,
            new Vector3(0.05f, 0.34f, 0.04f), new Vector3(15f, 35f, 0f), new Vector3(0.036f, 0.026f, 0.056f));
        MakeRicePart(riceBowl.transform, "Sesame2", GetSphereMesh(), matSesame,
            new Vector3(-0.07f, 0.32f, -0.02f), new Vector3(-10f, 110f, 0f), new Vector3(0.036f, 0.026f, 0.056f));
        MakeRicePart(riceBowl.transform, "Sesame3", GetSphereMesh(), matSesame,
            new Vector3(0.02f, 0.30f, -0.09f), new Vector3(20f, -40f, 0f), new Vector3(0.034f, 0.025f, 0.052f));

        var sc = riceBowl.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.68f;
        riceBowl.AddComponent<RunnerCoin>();
    }

    static void MakeRicePart(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localEulerAngles = localEuler;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void SpawnPowerup(Transform parent, int lane, float z, RunnerPowerup.Type type)
    {
        var go = new GameObject("Powerup_" + type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(LaneX(lane), 1.15f, z);

        var sc = go.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.92f;

        var pu = go.AddComponent<RunnerPowerup>();
        pu.type = type;

        if (type == RunnerPowerup.Type.Shield)
        {
            Sphere(go.transform, "BubbleCore", Vector3.zero, Vector3.one * 0.82f, matShieldItem, false);
            var ring = Box(go.transform, "Ring", Vector3.zero, new Vector3(1.12f, 0.14f, 1.12f), matLampGlow, false);
            ring.transform.localRotation = Quaternion.Euler(35f, 25f, 0f);
        }
        else
        {
            // 海星磁铁（双十字星造型）
            var a = Box(go.transform, "StarA", Vector3.zero, new Vector3(0.95f, 0.28f, 0.28f), matMagnetItem, false);
            a.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            var b = Box(go.transform, "StarB", Vector3.zero, new Vector3(0.28f, 0.95f, 0.28f), matMagnetItem, false);
            b.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            Sphere(go.transform, "StarCore", Vector3.zero, Vector3.one * 0.48f, matLighthouseLight, false);
        }
    }

    void SpawnBoostPad(Transform parent, int lane, float z)
    {
        var pad = Box(parent, "BoostPad", new Vector3(LaneX(lane), 0.025f, z),
            new Vector3(2.25f, 0.05f, 4.4f), matBoostPad, true);
        var col = pad.GetComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(1f, 8f, 1f);
        pad.AddComponent<RunnerBoostPad>();
    }

    // ==================== 6. 几何体与程序化材质工具 ====================

    static float LaneX(int lane) => (lane - 1) * 3f;

    static Mesh GetSphereMesh()
    {
        if (sphereMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        return sphereMesh;
    }

    static Mesh GetCylinderMesh()
    {
        if (cylinderMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        return cylinderMesh;
    }

    static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!withCollider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject Sphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = GetSphereMesh();
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (withCollider) go.AddComponent<SphereCollider>();
        return go;
    }

    static GameObject Cylinder(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = GetCylinderMesh();
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (withCollider) go.AddComponent<CapsuleCollider>();
        return go;
    }

    void BuildMaterials()
    {
        if (matRoad != null) return;

        // 栈道海滨暖柚木甲板纹理（中深暖木色 + 清晰深棕木缝，低反光不刺眼，与蓝白角色/珍珠/障碍形成高对比度）
        matRoad = Mat("RoadPierMat", Color.white, 0.14f, 0f);
        matRoad.mainTexture = CreatePierPlankTexture();
        matRoad.mainTextureScale = new Vector2(1f, 8f);

        matDeckTrim = Mat("DeckTrimMat", new Color(0.16f, 0.34f, 0.54f), 0.25f, 0f);
        matStripe = Mat("StripeMat", new Color(0.98f, 0.96f, 0.88f), 0.20f, 0.22f);
        matRailWhite = Mat("RailWhiteMat", new Color(0.95f, 0.98f, 1f), 0.35f, 0f);
        matRailBlue = Mat("RailBlueMat", new Color(0.32f, 0.68f, 0.94f), 0.45f, 0.05f);
        matLampGlow = Mat("LampGlowMat", new Color(0.65f, 0.95f, 1f), 0.85f, 0.95f);

        matIceCrystal = Mat("IceCrystalMat", new Color(0.42f, 0.82f, 0.98f), 0.88f, 0.22f);
        matIceDark = Mat("IceDarkMat", new Color(0.20f, 0.56f, 0.85f), 0.78f, 0.10f);

        // 珊瑚橙白斜纹：一眼识别“跳/滑”警示障碍
        matBarrierCoral = Mat("BarrierCoralMat", Color.white, 0.42f, 0.10f);
        matBarrierCoral.mainTexture = CreateWarningStripeTexture(new Color(0.98f, 0.42f, 0.34f), new Color(1f, 0.96f, 0.90f));

        matArchBeam = Mat("ArchBeamMat", new Color(0.16f, 0.48f, 0.82f), 0.52f, 0.10f);

        // 大米饭 + 海蓝青花瓷碗材质
        matRiceWhite = Mat("RiceWhiteMat", new Color(0.99f, 0.98f, 0.94f), 0.32f, 0.28f);
        matBowlBlue = Mat("BowlBlueMat", new Color(0.14f, 0.44f, 0.78f), 0.72f, 0.08f);
        matBowlRim = Mat("BowlRimMat", new Color(0.96f, 0.94f, 0.86f), 0.55f, 0.08f);
        matSesame = Mat("SesameMat", new Color(0.10f, 0.09f, 0.08f), 0.35f, 0f);

        matShieldItem = Mat("ShieldItemMat", new Color(0.32f, 0.92f, 1f), 0.95f, 0.85f);
        matMagnetItem = Mat("MagnetItemMat", new Color(1.0f, 0.76f, 0.18f), 0.88f, 0.70f);

        // 鲜明黄色动态前进箭头加速带（使用 _EmissionMap 仅让黄色箭头发光，绝不漂白）
        var boostTex = CreateBoostChevronTexture();
        matBoostPad = Mat("BoostPadMat", Color.white, 0.35f, 0f);
        matBoostPad.mainTexture = boostTex;
        matBoostPad.EnableKeyword("_EMISSION");
        matBoostPad.SetTexture("_EmissionMap", boostTex);
        matBoostPad.SetColor("_EmissionColor", new Color(0.55f, 0.42f, 0.05f));

        matSand = Mat("SandMat", new Color(0.95f, 0.88f, 0.70f), 0.12f, 0f);
        matIslandGreen = Mat("IslandGreenMat", new Color(0.30f, 0.76f, 0.58f), 0.20f, 0f);
        matLighthouseRed = Mat("LighthouseRedMat", new Color(0.92f, 0.34f, 0.32f), 0.30f, 0.05f);
        matLighthouseLight = Mat("LighthouseLightMat", new Color(1.0f, 0.90f, 0.48f), 0.90f, 1.15f);
    }

    static Material Mat(string name, Color c, float smooth, float emission)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh) { name = name, color = c };
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", 0f);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    static Texture2D CreatePierPlankTexture()
    {
        const int w = 256, h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        // 温润中深柚木甲板配色：层次分明、绝不发白过曝
        Color woodA = new Color(0.50f, 0.34f, 0.21f);
        Color woodB = new Color(0.45f, 0.30f, 0.18f);
        Color woodC = new Color(0.54f, 0.38f, 0.24f);
        Color seam = new Color(0.22f, 0.13f, 0.07f);
        Color sideTrim = new Color(0.24f, 0.42f, 0.58f);

        for (int y = 0; y < h; y++)
        {
            int plankRow = y / 32;
            int localY = y % 32;
            bool isHorizSeam = localY < 3;
            for (int x = 0; x < w; x++)
            {
                Color c = (plankRow % 3 == 0) ? woodA : ((plankRow % 3 == 1) ? woodB : woodC);

                // 两侧海蓝镶边，凸显栈道边界
                if (x < 14 || x > w - 15)
                {
                    c = sideTrim;
                }
                else
                {
                    // 细微木纹纹理与单块木板明暗渐变
                    float grain = Mathf.Sin(x * 0.18f + plankRow * 2.1f) * 0.022f
                                + Mathf.Sin(y * 0.55f + x * 0.05f) * 0.012f;
                    float bevel = (localY == 3 || localY == 4) ? 0.03f : 0f;
                    c = new Color(
                        Mathf.Clamp01(c.r + grain + bevel),
                        Mathf.Clamp01(c.g + grain * 0.85f + bevel),
                        Mathf.Clamp01(c.b + grain * 0.7f + bevel),
                        1f
                    );
                }

                // 清晰深棕横向木板缝
                if (isHorizSeam) c = seam;

                // 错位纵向拼接缝
                int offsetX = (plankRow % 2) * 44;
                if (((x + offsetX) % 86) < 2 && x >= 14 && x <= w - 15)
                    c = Color.Lerp(c, seam, 0.72f);

                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return tex;
    }

    static Texture2D CreateWarningStripeTexture(Color c1, Color c2)
    {
        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool stripe = ((x + y) / 16) % 2 == 0;
                tex.SetPixel(x, y, stripe ? c1 : c2);
            }
        }
        tex.Apply();
        return tex;
    }

    static Texture2D CreateBoostChevronTexture()
    {
        const int s = 256;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        // 经典高对比度深琥珀底 + 鲜亮明黄前进大箭头 + 深棕边线
        Color bg = new Color(0.20f, 0.14f, 0.04f);
        Color borderYellow = new Color(0.98f, 0.78f, 0.08f);
        Color arrowOuter = new Color(0.98f, 0.68f, 0.04f);
        Color arrowBright = new Color(1.00f, 0.92f, 0.14f);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                Color c = bg;

                // 两侧明亮黄色边轨
                if (x < 16 || x > s - 17)
                {
                    c = borderYellow;
                }
                else
                {
                    // 前进方向（+Z 对应 Cube 顶面贴图的 -V 方向），使 V 形箭头尖端严格朝向 +Z 前方
                    float dx = Mathf.Abs(x - s * 0.5f);
                    int phase = ((int)(y - dx * 1.05f) % 85 + 85) % 85;
                    if (dx < s * 0.42f)
                    {
                        if (phase >= 22 && phase <= 54) c = arrowOuter;
                        if (phase >= 28 && phase <= 48) c = arrowBright;
                    }
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return tex;
    }
}
