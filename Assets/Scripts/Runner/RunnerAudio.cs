using UnityEngine;

/// <summary>
/// 程序化海洋风音效系统：无需外部音频素材，运行时实时合成清脆水滴/风铃/跳跃/滑铲/破盾/冲刺等音效，
/// 并支持连吃珍珠五声音阶升调与柔和海浪氛围声。
/// </summary>
public class RunnerAudio : MonoBehaviour
{
    public static RunnerAudio Instance { get; private set; }

    public bool muted;

    AudioSource sfxSource;
    AudioSource jingleSource;
    AudioSource ambientSource;

    AudioClip clipJump;
    AudioClip clipLand;
    AudioClip clipLane;
    AudioClip clipSlide;
    AudioClip clipCoin;
    AudioClip clipPowerup;
    AudioClip clipShieldBreak;
    AudioClip clipBoost;
    AudioClip clipHit;
    AudioClip clipGameOver;
    AudioClip clipMilestone;
    AudioClip clipOceanAmbient;

    // 大调五声音阶倍率，用于连吃米饭升调（C5 D5 E5 G5 A5 C6 D6 E6）
    static readonly float[] PentatonicPitches = { 1.0f, 1.122f, 1.260f, 1.498f, 1.682f, 2.0f, 2.245f, 2.520f };
    float lastCoinSfxTime = -10f;
    const float CoinSfxCooldown = 0.22f;

    public static RunnerAudio EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("RunnerAudio");
        return go.AddComponent<RunnerAudio>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        muted = PlayerPrefs.GetInt("Runner_Muted", 0) == 1;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        jingleSource = gameObject.AddComponent<AudioSource>();
        jingleSource.playOnAwake = false;
        jingleSource.spatialBlend = 0f;

        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.playOnAwake = false;
        ambientSource.loop = true;
        ambientSource.spatialBlend = 0f;
        ambientSource.volume = muted ? 0f : 0.14f;

        BuildClips();
        ambientSource.clip = clipOceanAmbient;
        ambientSource.Play();
    }

    public void ToggleMute()
    {
        muted = !muted;
        PlayerPrefs.SetInt("Runner_Muted", muted ? 1 : 0);
        if (ambientSource != null) ambientSource.volume = muted ? 0f : 0.14f;
    }

    public void PlayJump() { Play(clipJump, 0.34f, Random.Range(0.96f, 1.06f)); }
    public void PlayLand() { Play(clipLand, 0.24f, Random.Range(0.92f, 1.08f)); }
    public void PlayLaneSwitch() { Play(clipLane, 0.22f, Random.Range(0.95f, 1.12f)); }
    public void PlaySlide() { Play(clipSlide, 0.28f, Random.Range(0.95f, 1.05f)); }
    public void PlayPowerup() { Play(clipPowerup, 0.42f, 1.0f); }
    public void PlayShieldBreak() { Play(clipShieldBreak, 0.50f, 1.0f); }
    public void PlayBoost() { Play(clipBoost, 0.42f, 1.0f); }
    public void PlayHit() { Play(clipHit, 0.78f, 1.0f); }
    public void PlayMilestone() { Play(clipMilestone, 0.45f, 1.0f); }

    /// <summary>播放一小段原创俏皮落败小音乐（游戏结束）。</summary>
    public void PlayGameOverJingle()
    {
        if (muted || clipGameOver == null || jingleSource == null) return;
        jingleSource.Stop();
        jingleSource.clip = clipGameOver;
        jingleSource.volume = 0.56f;
        jingleSource.PlayDelayed(0.08f);
    }

    public void PlayCoin(int combo)
    {
        // 节流：连吃整排或磁铁狂吸时至少间隔 0.22s 响一次，轻快悦耳不吵耳朵
        if (Time.unscaledTime - lastCoinSfxTime < CoinSfxCooldown) return;
        lastCoinSfxTime = Time.unscaledTime;

        int idx = Mathf.Clamp((combo - 1) % PentatonicPitches.Length, 0, PentatonicPitches.Length - 1);
        Play(clipCoin, 0.20f, PentatonicPitches[idx]);
    }

    void Play(AudioClip clip, float volume, float pitch)
    {
        if (muted || clip == null || sfxSource == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, volume);
    }

    void BuildClips()
    {
        const int sr = 22050;

        // 1) 跳跃：轻快上扬气泡音
        clipJump = CreateClip("SFX_Jump", 0.17f, sr, (t, dur) =>
        {
            float p = t / dur;
            float freq = Mathf.Lerp(320f, 760f, Mathf.Sqrt(p));
            float env = Mathf.Sin(p * Mathf.PI) * (1f - p * 0.35f);
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.2f) * env;
        });

        // 2) 落地：轻柔低频水拍
        clipLand = CreateClip("SFX_Land", 0.11f, sr, (t, dur) =>
        {
            float p = t / dur;
            float freq = Mathf.Lerp(170f, 65f, p);
            float env = Mathf.Pow(1f - p, 2f);
            float noise = (Random.value * 2f - 1f) * 0.22f * env;
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + noise) * env;
        });

        // 3) 换道：清脆微风嗖声
        clipLane = CreateClip("SFX_Lane", 0.10f, sr, (t, dur) =>
        {
            float p = t / dur;
            float freq = Mathf.Lerp(440f, 620f, p);
            float env = Mathf.Sin(p * Mathf.PI) * 0.65f;
            float whoosh = (Random.value * 2f - 1f) * 0.3f * env;
            return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f * env + whoosh;
        });

        // 4) 滑铲：水花滑行声
        clipSlide = CreateClip("SFX_Slide", 0.26f, sr, (t, dur) =>
        {
            float p = t / dur;
            float freq = Mathf.Lerp(460f, 180f, p);
            float env = Mathf.Sin(Mathf.Min(1f, p * 4f) * Mathf.PI * 0.5f) * (1f - p);
            float splash = (Random.value * 2f - 1f) * 0.45f;
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.4f + splash) * env;
        });

        // 5) 珍珠/泡泡：晶莹风铃水滴音（配合 pitch 升调）
        clipCoin = CreateClip("SFX_Coin", 0.19f, sr, (t, dur) =>
        {
            float p = t / dur;
            float env = Mathf.Exp(-p * 6.5f) * Mathf.Min(1f, p * 35f);
            float s1 = Mathf.Sin(2f * Mathf.PI * 660f * t);
            float s2 = Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.45f;
            float s3 = Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.15f;
            return (s1 + s2 + s3) * 0.6f * env;
        });

        // 6) 道具：明亮上行三和弦
        clipPowerup = CreateClip("SFX_Powerup", 0.38f, sr, (t, dur) =>
        {
            float p = t / dur;
            float note = p < 0.33f ? 523.25f : (p < 0.66f ? 659.25f : 783.99f);
            float localP = (p * 3f) % 1f;
            float env = Mathf.Exp(-localP * 3.5f) * (1f - p * 0.2f);
            return (Mathf.Sin(2f * Mathf.PI * note * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * note * t)) * 0.65f * env;
        });

        // 7) 破盾：晶莹水泡炸裂
        clipShieldBreak = CreateClip("SFX_ShieldBreak", 0.34f, sr, (t, dur) =>
        {
            float p = t / dur;
            float env = Mathf.Exp(-p * 5.2f);
            float freq = Mathf.Lerp(920f, 220f, p);
            float chime = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * t) * 0.25f;
            float burst = (Random.value * 2f - 1f) * 0.45f * Mathf.Exp(-p * 9f);
            return (chime + burst) * env;
        });

        // 8) 加速带：能量涌升和弦
        clipBoost = CreateClip("SFX_Boost", 0.42f, sr, (t, dur) =>
        {
            float p = t / dur;
            float freq = Mathf.Lerp(320f, 1080f, p * p);
            float env = Mathf.Sin(p * Mathf.PI);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                       + Mathf.Sin(2f * Mathf.PI * (freq * 1.25f) * t) * 0.3f;
            float wind = (Random.value * 2f - 1f) * 0.2f;
            return (tone + wind) * env;
        });

        // 9) 撞击：厚重碰撞 + 下滑音
        clipHit = CreateClip("SFX_Hit", 0.36f, sr, (t, dur) =>
        {
            float p = t / dur;
            float env = Mathf.Exp(-p * 5.5f);
            float freq = Mathf.Lerp(185f, 52f, p);
            float thud = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.85f;
            float crunch = (Random.value * 2f - 1f) * 0.55f * Mathf.Exp(-p * 11f);
            return (thud + crunch) * env;
        });

        // 10) 游戏结束失败小音乐（原创复古俏皮下行落败乐句，约 1.85 秒，含低音伴奏与滑音收尾）
        clipGameOver = BuildGameOverJingle(sr);

        // 11) 里程碑：欢快四音海铃
        clipMilestone = CreateClip("SFX_Milestone", 0.48f, sr, (t, dur) =>
        {
            float p = t / dur;
            float f = p < 0.25f ? 523.25f : (p < 0.5f ? 659.25f : (p < 0.75f ? 783.99f : 1046.5f));
            float lp = (p * 4f) % 1f;
            float env = Mathf.Exp(-lp * 3.8f);
            return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * 0.65f * env;
        });

        // 11) 柔和海浪环境循环（平滑低通滤波模拟潮汐呼吸）
        int len = sr * 4;
        float[] wave = new float[len];
        float lpState = 0f;
        for (int i = 0; i < len; i++)
        {
            float p = (float)i / len;
            float raw = Random.value * 2f - 1f;
            lpState = Mathf.Lerp(lpState, raw, 0.045f);
            float swell = 0.55f + 0.45f * Mathf.Sin(p * Mathf.PI * 2f);
            wave[i] = lpState * swell * 0.65f;
        }
        clipOceanAmbient = AudioClip.Create("Ambient_Ocean", len, 1, sr, false);
        clipOceanAmbient.SetData(wave, 0);
    }

    static AudioClip BuildGameOverJingle(int sr)
    {
        // 原创俏皮下行乐句：G5 -> E5 -> Eb5 -> D5 -> C5 -> B4 -> (A4 滑落至 F4)
        float[] startTimes = { 0.00f, 0.14f, 0.28f, 0.44f, 0.62f, 0.80f, 1.00f };
        float[] durations  = { 0.12f, 0.12f, 0.14f, 0.15f, 0.15f, 0.17f, 0.78f };
        float[] freqsStart = { 783.99f, 659.25f, 622.25f, 587.33f, 523.25f, 493.88f, 440.00f };
        float[] freqsEnd   = { 783.99f, 659.25f, 622.25f, 587.33f, 523.25f, 493.88f, 349.23f };
        float[] bassFreqs  = { 261.63f, 261.63f, 246.94f, 233.08f, 220.00f, 196.00f, 174.61f };

        float totalDur = 1.85f;
        int totalSamples = Mathf.RoundToInt(totalDur * sr);
        float[] data = new float[totalSamples];

        for (int n = 0; n < startTimes.Length; n++)
        {
            int s0 = Mathf.RoundToInt(startTimes[n] * sr);
            int count = Mathf.RoundToInt(durations[n] * sr);
            float phaseLead = 0f;
            float phaseBass = 0f;
            bool isFinalSlide = (n == startTimes.Length - 1);

            for (int i = 0; i < count && (s0 + i) < totalSamples; i++)
            {
                float p = (float)i / count;
                float t = (float)i / sr;

                // 尾音加入轻微俏皮滑音 + 柔和颤音
                float f = isFinalSlide
                    ? Mathf.Lerp(freqsStart[n], freqsEnd[n], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.18f) / 0.65f)))
                      * (1f + Mathf.Sin(t * 28f) * 0.012f * p)
                    : freqsStart[n];

                phaseLead += 2f * Mathf.PI * f / sr;
                phaseBass += 2f * Mathf.PI * bassFreqs[n] / sr;

                // 温暖的复古马林巴+圆润方波混合音色（类似经典平台游戏但清亮柔和）
                float tri = Mathf.Asin(Mathf.Sin(phaseLead)) * (2f / Mathf.PI);
                float softSquare = (float)System.Math.Tanh(Mathf.Sin(phaseLead) * 2.2f);
                float lead = tri * 0.55f + softSquare * 0.30f + Mathf.Sin(phaseLead * 2f) * 0.15f;
                float bass = Mathf.Sin(phaseBass) * 0.28f;

                float attack = Mathf.Min(1f, p * 18f);
                float release = isFinalSlide ? Mathf.Pow(1f - p, 1.35f) : Mathf.Pow(1f - p, 0.85f);
                float env = attack * release;

                data[s0 + i] = Mathf.Clamp(data[s0 + i] + (lead + bass) * env * 0.72f, -0.95f, 0.95f);
            }
        }

        var clip = AudioClip.Create("SFX_GameOverJingle", totalSamples, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip CreateClip(string name, float duration, int sampleRate, System.Func<float, float, float> sampleFunc)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / sampleRate;
            data[i] = Mathf.Clamp(sampleFunc(t, duration), -0.95f, 0.95f);
        }
        var clip = AudioClip.Create(name, count, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
