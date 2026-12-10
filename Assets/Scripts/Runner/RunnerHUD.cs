using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 现代自适应海洋风 UGUI 界面：程序化自动构建全套界面，无需手动拖拽 Prefab。
/// 包含：待机标题界面、局内 HUD（分数/距离/连击/珍珠/速度/道具进度条/浮动横幅）、暂停面板、结算与新纪录面板。
/// </summary>
public class RunnerHUD : MonoBehaviour
{
    public static RunnerHUD Instance { get; private set; }
    public static int score;

    Font uiFont;
    Canvas canvas;
    Sprite roundedSprite;
    Sprite whiteSprite;

    // 面板根节点
    GameObject readyPanel;
    GameObject playingPanel;
    GameObject pausePanel;
    GameObject deadPanel;

    // 标题页文本
    Text readyBestText;

    // 局内文本与控件
    Text scoreText;
    Text distText;
    Text coinText;
    Text speedText;
    Text comboText;
    GameObject comboBadge;
    Text muteBtnLabel;

    // 道具计时条
    GameObject shieldRow, magnetRow, boostRow;
    Image shieldFill, magnetFill, boostFill;
    Text shieldTimeText, magnetTimeText, boostTimeText;

    // 浮动提示与里程碑横幅
    GameObject toastBox;
    Text toastText;
    float toastTimer;

    GameObject bannerBox;
    Text bannerText;
    float bannerTimer;

    // 结算文本
    Text deadScoreText;
    Text deadDetailText;
    GameObject newBestBadge;

    RunnerController.GameState lastRenderedState = (RunnerController.GameState)(-1);
    int lastComboShown;
    float comboPunch;

    // 海洋配色
    static readonly Color ColCardBg = new Color(0.05f, 0.18f, 0.34f, 0.72f);
    static readonly Color ColPanelBg = new Color(0.04f, 0.15f, 0.29f, 0.86f);
    static readonly Color ColAccentCyan = new Color(0.32f, 0.86f, 1.0f, 1f);
    static readonly Color ColAccentGold = new Color(1.0f, 0.85f, 0.32f, 1f);
    static readonly Color ColAccentCoral = new Color(1.0f, 0.46f, 0.38f, 1f);
    static readonly Color ColAccentMint = new Color(0.28f, 0.96f, 0.78f, 1f);
    static readonly Color ColBtnPrimary = new Color(0.14f, 0.66f, 0.96f, 1f);
    static readonly Color ColBtnSecondary = new Color(0.12f, 0.30f, 0.50f, 0.92f);

    void Awake()
    {
        Instance = this;
        score = 0;
        uiFont = LoadBestFont();
        CreateUISprites();
        EnsureEventSystem();
        BuildUI();
    }

    public static void AddScore(int v)
    {
        score += v;
    }

    public static void ShowToast(string msg, float duration = 2.2f)
    {
        if (Instance == null || Instance.toastText == null) return;
        Instance.toastText.text = msg;
        Instance.toastBox.SetActive(true);
        Instance.toastTimer = duration;
    }

    public static void ShowBanner(string msg, float duration = 2.6f)
    {
        if (Instance == null || Instance.bannerText == null) return;
        Instance.bannerText.text = msg;
        Instance.bannerBox.SetActive(true);
        Instance.bannerTimer = duration;
    }

    void Update()
    {
        var runner = RunnerController.Instance;
        if (runner == null) return;

        // 1) 状态切换时更新对应面板可见性
        if (runner.State != lastRenderedState)
        {
            lastRenderedState = runner.State;
            readyPanel.SetActive(runner.State == RunnerController.GameState.Ready);
            playingPanel.SetActive(runner.State == RunnerController.GameState.Playing || runner.State == RunnerController.GameState.Paused);
            pausePanel.SetActive(runner.State == RunnerController.GameState.Paused);
            deadPanel.SetActive(runner.State == RunnerController.GameState.Dead);

            if (runner.State == RunnerController.GameState.Ready)
            {
                readyBestText.text = string.Format("历史最佳：{0} 分  |  最远 {1} 米", runner.BestScore, runner.BestDistance);
            }
            else if (runner.State == RunnerController.GameState.Dead)
            {
                deadScoreText.text = runner.TotalScore.ToString();
                deadDetailText.text = string.Format(
                    "奔跑距离：{0} 米\n干掉米饭：{1} 碗\n最高连击：x{2}\n历史最佳：{3} 分",
                    Mathf.FloorToInt(runner.Distance), runner.Coins, runner.MaxCombo, runner.BestScore);
                newBestBadge.SetActive(runner.IsNewBest);
            }
        }

        // 2) 局内实时数值刷新
        if (runner.State == RunnerController.GameState.Playing || runner.State == RunnerController.GameState.Paused)
        {
            scoreText.text = runner.TotalScore.ToString("N0");
            distText.text = Mathf.FloorToInt(runner.Distance) + " 米";
            coinText.text = runner.Coins.ToString();
            speedText.text = (runner.speed + (runner.IsBoosting ? 6f : 0f)).ToString("F1") + " m/s";

            // 连击徽章与弹跳动效
            bool showCombo = runner.Combo >= 2;
            if (comboBadge.activeSelf != showCombo) comboBadge.SetActive(showCombo);
            if (showCombo)
            {
                if (runner.Combo != lastComboShown)
                {
                    lastComboShown = runner.Combo;
                    comboPunch = 1f;
                }
                comboText.text = string.Format("连击 {0}  (x{1}倍率)", runner.Combo, runner.Multiplier);
                comboPunch = Mathf.MoveTowards(comboPunch, 0f, Time.unscaledDeltaTime * 5f);
                float sc = 1f + comboPunch * 0.16f;
                comboBadge.transform.localScale = new Vector3(sc, sc, 1f);
            }

            // 道具状态条
            UpdateBar(shieldRow, shieldFill, shieldTimeText, runner.ShieldRemaining, runner.ShieldDurationMax);
            UpdateBar(magnetRow, magnetFill, magnetTimeText, runner.MagnetRemaining, runner.MagnetDurationMax);
            UpdateBar(boostRow, boostFill, boostTimeText, runner.BoostRemaining, runner.BoostDurationMax);

            if (muteBtnLabel != null && RunnerAudio.Instance != null)
                muteBtnLabel.text = RunnerAudio.Instance.muted ? "静音" : "声音";
        }

        // 3) 浮动提示与里程碑计时
        if (toastTimer > 0f)
        {
            toastTimer -= Time.unscaledDeltaTime;
            if (toastTimer <= 0f && toastBox != null) toastBox.SetActive(false);
        }
        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.unscaledDeltaTime;
            if (bannerTimer <= 0f && bannerBox != null) bannerBox.SetActive(false);
        }
    }

    static void UpdateBar(GameObject row, Image fill, Text label, float remain, float max)
    {
        bool active = remain > 0.01f;
        if (row.activeSelf != active) row.SetActive(active);
        if (!active) return;
        fill.fillAmount = max > 0.01f ? Mathf.Clamp01(remain / max) : 0f;
        label.text = remain.ToString("F1") + "s";
    }

    // ==================== UGUI 构建 ====================

    void BuildUI()
    {
        var canvasGo = new GameObject("RunnerCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 安全区容器：适配手机全面屏挖孔/圆角（电脑端等同全屏）
        var safeRoot = CreateRect("SafeAreaRoot", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        ApplySafeArea(safeRoot.GetComponent<RectTransform>());

        BuildReadyPanel(safeRoot.transform);
        BuildPlayingPanel(safeRoot.transform);
        BuildPausePanel(canvasGo.transform);
        BuildDeadPanel(canvasGo.transform);

        readyPanel.SetActive(false);
        playingPanel.SetActive(false);
    }

    static void ApplySafeArea(RectTransform rt)
    {
        if (rt == null || Screen.width <= 0 || Screen.height <= 0) return;
        Rect sa = Screen.safeArea;
        Vector2 min = sa.position;
        Vector2 max = sa.position + sa.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        rt.anchorMin = min;
        rt.anchorMax = max;
    }

    void BuildReadyPanel(Transform parent)
    {
        bool mobile = RunnerController.IsMobilePlatform;
        readyPanel = CreateRect("ReadyPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 顶部柔和标题区（中间留白展示可爱的 3D 角色与海景）
        var topBox = CreateCard("TitleCard", readyPanel.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(540f, 128f), ColCardBg);

        CreateText("Title", topBox.transform, "碧浪逐风 · OCEAN DASH", 38, FontStyle.Bold, Color.white,
            new Vector2(0f, 18f), new Vector2(500f, 54f), TextAnchor.MiddleCenter);

        readyBestText = CreateText("Best", topBox.transform, "历史最佳：0 分  |  最远 0 米", 18, FontStyle.Normal, ColAccentCyan,
            new Vector2(0f, -28f), new Vector2(480f, 32f), TextAnchor.MiddleCenter);

        // 底部开始按钮与操作提示卡片（根据电脑/手机端自动切换文案）
        string startLabel = mobile ? "▶  点击开始奔跑" : "▶  开始奔跑  [Space]";
        var startBtn = CreateButton("StartBtn", readyPanel.transform, startLabel, 26, ColBtnPrimary,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 138f), new Vector2(310f, 64f));
        startBtn.onClick.AddListener(() => { if (RunnerController.Instance != null) RunnerController.Instance.StartRun(); });

        if (!mobile)
        {
            var quitBtn = CreateButton("QuitTopBtn", readyPanel.transform, "退出游戏", 15, ColBtnSecondary,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -42f), new Vector2(104f, 36f));
            quitBtn.onClick.AddListener(Application.Quit);
        }

        var hintBox = CreateCard("HintCard", readyPanel.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(680f, 54f), ColCardBg);
        string hintStr = mobile
            ? "[左右滑动] 换道     [上滑] 跳跃     [下滑] 滑铲 / 空中速降     [右上角] 暂停"
            : "[A / D] 左右换道     [Space / W] 跳跃     [S] 滑铲 / 空中速降     [P] 暂停";
        CreateText("Hints", hintBox.transform, hintStr, 17, FontStyle.Normal, new Color(0.88f, 0.96f, 1f),
            Vector2.zero, new Vector2(650f, 40f), TextAnchor.MiddleCenter);
    }

    void BuildPlayingPanel(Transform parent)
    {
        playingPanel = CreateRect("PlayingPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 左上：分数与距离卡片
        var leftCard = CreateCard("LeftCard", playingPanel.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -64f), new Vector2(244f, 92f), ColCardBg);
        CreateText("ScoreLbl", leftCard.transform, "SCORE", 13, FontStyle.Bold, ColAccentCyan,
            new Vector2(-58f, 26f), new Vector2(100f, 20f), TextAnchor.MiddleLeft);
        scoreText = CreateText("ScoreVal", leftCard.transform, "0", 30, FontStyle.Bold, Color.white,
            new Vector2(8f, 2f), new Vector2(210f, 38f), TextAnchor.MiddleLeft);
        distText = CreateText("DistVal", leftCard.transform, "0 米", 18, FontStyle.Normal, new Color(0.82f, 0.94f, 1f),
            new Vector2(8f, -28f), new Vector2(210f, 26f), TextAnchor.MiddleLeft);

        // 左上偏下：连击倍率徽章
        comboBadge = CreateCard("ComboBadge", playingPanel.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -134f), new Vector2(228f, 36f),
            new Color(0.95f, 0.56f, 0.16f, 0.92f));
        comboText = CreateText("ComboVal", comboBadge.transform, "连击 2 (x1)", 17, FontStyle.Bold, Color.white,
            Vector2.zero, new Vector2(216f, 30f), TextAnchor.MiddleCenter);
        comboBadge.SetActive(false);

        // 右上：珍珠 / 速度 / 功能按钮
        var rightCard = CreateCard("RightCard", playingPanel.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-148f, -64f), new Vector2(256f, 92f), ColCardBg);
        CreateText("PearlLbl", rightCard.transform, "● 米饭", 16, FontStyle.Bold, ColAccentCyan,
            new Vector2(-62f, 20f), new Vector2(96f, 26f), TextAnchor.MiddleLeft);
        coinText = CreateText("PearlVal", rightCard.transform, "0", 28, FontStyle.Bold, ColAccentGold,
            new Vector2(46f, 20f), new Vector2(115f, 34f), TextAnchor.MiddleRight);

        CreateText("SpdLbl", rightCard.transform, "航速", 15, FontStyle.Normal, new Color(0.75f, 0.90f, 1f),
            new Vector2(-62f, -20f), new Vector2(80f, 24f), TextAnchor.MiddleLeft);
        speedText = CreateText("SpdVal", rightCard.transform, "8.8 m/s", 18, FontStyle.Bold, Color.white,
            new Vector2(46f, -20f), new Vector2(120f, 26f), TextAnchor.MiddleRight);

        // 右上下方：声音 / 暂停按钮（手机端略微加大热区方便拇指点按）
        bool mobile = RunnerController.IsMobilePlatform;
        Vector2 btnSize = mobile ? new Vector2(96f, 44f) : new Vector2(76f, 34f);
        float btnY = mobile ? -140f : -134f;
        var muteBtn = CreateButton("MuteBtn", playingPanel.transform, "声音", mobile ? 17 : 15, ColBtnSecondary,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(mobile ? -198f : -178f, btnY), btnSize);
        muteBtnLabel = muteBtn.GetComponentInChildren<Text>();
        muteBtn.onClick.AddListener(() => { if (RunnerAudio.Instance != null) RunnerAudio.Instance.ToggleMute(); });

        var pauseBtn = CreateButton("PauseBtn", playingPanel.transform, "暂停", mobile ? 17 : 15, ColBtnSecondary,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(mobile ? -90f : -92f, btnY), btnSize);
        pauseBtn.onClick.AddListener(() => { if (RunnerController.Instance != null) RunnerController.Instance.TogglePause(); });

        // 左下：道具生效计时条（护盾 / 磁铁 / 冲刺）
        CreatePowerupRow("ShieldRow", playingPanel.transform, "护盾", ColAccentCyan, 132f, out shieldRow, out shieldFill, out shieldTimeText);
        CreatePowerupRow("MagnetRow", playingPanel.transform, "磁铁", ColAccentGold, 88f, out magnetRow, out magnetFill, out magnetTimeText);
        CreatePowerupRow("BoostRow", playingPanel.transform, "冲刺", ColAccentMint, 44f, out boostRow, out boostFill, out boostTimeText);

        // 中上方：里程碑大横幅
        bannerBox = CreateCard("BannerBox", playingPanel.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(420f, 48f),
            new Color(0.10f, 0.52f, 0.86f, 0.90f));
        bannerText = CreateText("BannerText", bannerBox.transform, "", 22, FontStyle.Bold, ColAccentGold,
            Vector2.zero, new Vector2(400f, 40f), TextAnchor.MiddleCenter);
        bannerBox.SetActive(false);

        // 中偏上：轻提示条
        toastBox = CreateCard("ToastBox", playingPanel.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(460f, 38f), ColCardBg);
        toastText = CreateText("ToastText", toastBox.transform, "", 17, FontStyle.Normal, Color.white,
            Vector2.zero, new Vector2(440f, 32f), TextAnchor.MiddleCenter);
        toastBox.SetActive(false);
    }

    void CreatePowerupRow(string name, Transform parent, string label, Color barColor, float bottomY,
        out GameObject row, out Image fill, out Text timeText)
    {
        row = CreateCard(name, parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(138f, bottomY), new Vector2(236f, 34f), ColCardBg);

        CreateText("Lbl", row.transform, label, 15, FontStyle.Bold, barColor,
            new Vector2(-84f, 0f), new Vector2(50f, 26f), TextAnchor.MiddleLeft);

        var bgObj = CreateCard("BarBg", row.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(6f, 0f), new Vector2(118f, 12f), new Color(1f, 1f, 1f, 0.16f));

        var fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        var fRt = fillObj.AddComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero;
        fRt.offsetMax = Vector2.zero;
        fill = fillObj.AddComponent<Image>();
        fill.sprite = whiteSprite;
        fill.color = barColor;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;

        timeText = CreateText("Time", row.transform, "0.0s", 14, FontStyle.Bold, Color.white,
            new Vector2(90f, 0f), new Vector2(46f, 24f), TextAnchor.MiddleRight);

        row.SetActive(false);
    }

    void BuildPausePanel(Transform parent)
    {
        bool mobile = RunnerController.IsMobilePlatform;
        pausePanel = CreateCard("PauseOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0.02f, 0.08f, 0.16f, 0.55f));

        var box = CreateCard("PauseBox", pausePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, mobile ? 260f : 310f), ColPanelBg);

        CreateText("Title", box.transform, "已暂停", 32, FontStyle.Bold, Color.white,
            new Vector2(0f, mobile ? 78f : 98f), new Vector2(300f, 44f), TextAnchor.MiddleCenter);

        var resumeBtn = CreateButton("ResumeBtn", box.transform, mobile ? "继续奔跑" : "继续奔跑  [P]", 20, ColBtnPrimary,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, mobile ? 10f : 32f), new Vector2(240f, 48f));
        resumeBtn.onClick.AddListener(() => { if (RunnerController.Instance != null) RunnerController.Instance.TogglePause(); });

        var restartBtn = CreateButton("RestartBtn", box.transform, mobile ? "重新开始" : "重新开始  [R]", 20, ColBtnSecondary,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, mobile ? -54f : -28f), new Vector2(240f, 48f));
        restartBtn.onClick.AddListener(() => { if (RunnerController.Instance != null) RunnerController.Instance.RestartRun(); });

        if (!mobile)
        {
            var quitBtn = CreateButton("QuitPauseBtn", box.transform, "退出游戏", 18, new Color(0.45f, 0.18f, 0.22f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -88f), new Vector2(240f, 44f));
            quitBtn.onClick.AddListener(Application.Quit);
        }

        pausePanel.SetActive(false);
    }

    void BuildDeadPanel(Transform parent)
    {
        bool mobile = RunnerController.IsMobilePlatform;
        deadPanel = CreateCard("DeadOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0.02f, 0.09f, 0.18f, 0.58f));

        var box = CreateCard("DeadBox", deadPanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 385f), ColPanelBg);

        CreateText("Title", box.transform, "被浪花拦住啦！", 32, FontStyle.Bold, ColAccentCoral,
            new Vector2(0f, 142f), new Vector2(380f, 46f), TextAnchor.MiddleCenter);

        newBestBadge = CreateCard("NewBestBadge", box.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 96f), new Vector2(180f, 32f),
            new Color(0.95f, 0.68f, 0.12f, 0.95f));
        CreateText("NewBestTxt", newBestBadge.transform, "★ 刷新最高纪录！", 16, FontStyle.Bold, Color.white,
            Vector2.zero, new Vector2(170f, 28f), TextAnchor.MiddleCenter);
        newBestBadge.SetActive(false);

        deadScoreText = CreateText("FinalScore", box.transform, "0", 52, FontStyle.Bold, ColAccentGold,
            new Vector2(0f, 42f), new Vector2(360f, 64f), TextAnchor.MiddleCenter);

        deadDetailText = CreateText("Details", box.transform, "", 19, FontStyle.Normal, new Color(0.86f, 0.95f, 1f),
            new Vector2(0f, -44f), new Vector2(360f, 112f), TextAnchor.MiddleCenter);

        string retryLabel = mobile ? "再来一局" : "再来一局  [Space / R]";
        var retryBtn = CreateButton("RetryBtn", box.transform, retryLabel, 22, ColBtnPrimary,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -138f), new Vector2(280f, 54f));
        retryBtn.onClick.AddListener(() => { if (RunnerController.Instance != null) RunnerController.Instance.RestartRun(); });

        deadPanel.SetActive(false);
    }

    // ==================== UI 工厂辅助 ====================

    static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return go;
    }

    GameObject CreateCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        var go = CreateRect(name, parent, anchorMin, anchorMax, anchoredPos, sizeDelta);
        var img = go.AddComponent<Image>();
        img.color = color;
        if (roundedSprite != null && sizeDelta != Vector2.zero)
        {
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
        }
        return go;
    }

    Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color,
        Vector2 pos, Vector2 size, TextAnchor align)
    {
        var go = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var txt = go.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(1f, -1f);
        return txt;
    }

    Button CreateButton(string name, Transform parent, string label, int fontSize, Color bgColor,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var go = CreateCard(name, parent, anchorMin, anchorMax, pos, size, bgColor);
        var btn = go.AddComponent<Button>();
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        var colors = btn.colors;
        colors.normalColor = bgColor;
        colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.18f);
        colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.18f);
        btn.colors = colors;
        btn.onClick.AddListener(() =>
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        });

        CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, Color.white,
            Vector2.zero, size, TextAnchor.MiddleCenter);
        return btn;
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null && EventSystem.current.gameObject.activeInHierarchy) return;
        var existing = FindObjectOfType<EventSystem>(true);
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            return;
        }
        var es = new GameObject("RunnerEventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    void CreateUISprites()
    {
        // 纯白 Sprite（确保 Image.Type.Filled 严格按 fillAmount 裁剪）
        var wTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var wPixels = new Color[16];
        for (int i = 0; i < wPixels.Length; i++) wPixels[i] = Color.white;
        wTex.SetPixels(wPixels);
        wTex.Apply();
        whiteSprite = Sprite.Create(wTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

        // 精致圆角 9-Slice Sprite
        const int sz = 32;
        const float r = 10f;
        var rTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        rTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float dx = Mathf.Max(0f, Mathf.Max(r - px, px - (sz - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - py, py - (sz - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);
                rTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        rTex.Apply();
        roundedSprite = Sprite.Create(rTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
    }

    static Font LoadBestFont()
    {
        try
        {
            // 同时覆盖 Windows、Android (Noto Sans CJK / Droid Sans Fallback / sans-serif) 与 iOS/macOS 中文字体
            var osFont = Font.CreateDynamicFontFromOSFont(
                new[]
                {
                    "Microsoft YaHei UI", "Microsoft YaHei",
                    "Noto Sans CJK SC", "Noto Sans SC", "Droid Sans Fallback", "sans-serif",
                    "PingFang SC", "SimHei", "Arial"
                }, 28);
            if (osFont != null) return osFont;
        }
        catch { }

        var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }
}
