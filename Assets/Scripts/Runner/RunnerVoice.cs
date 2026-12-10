using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色游戏内语音管理器（大肥鱼语音系统）：
/// 自动加载 Assets/Resources/Voices/ 下按前缀分类的语音（start / coin / boost / shield / magnet / shield_break / milestone / fail），
/// 支持随机防重复、冷却防刷屏、高优先级打断（失败/冲刺/破盾/开局）以及与全局静音开关同步。
/// </summary>
public class RunnerVoice : MonoBehaviour
{
    public static RunnerVoice Instance { get; private set; }

    public enum VoiceEvent
    {
        Start,
        Coin,
        Boost,
        Shield,
        Magnet,
        ShieldBreak,
        Milestone,
        Fail
    }

    [Range(0f, 1.2f)]
    public float voiceVolume = 0.95f;

    AudioSource voiceSource;
    readonly Dictionary<VoiceEvent, List<AudioClip>> banks = new Dictionary<VoiceEvent, List<AudioClip>>();
    readonly Dictionary<VoiceEvent, int> lastPlayedIndex = new Dictionary<VoiceEvent, int>();

    float lastAnyVoiceTime = -10f;
    float lastCoinVoiceTime = -10f;
    int currentPriority;

    public static RunnerVoice EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("RunnerVoice");
        return go.AddComponent<RunnerVoice>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.spatialBlend = 0f;

        LoadVoiceBanks();
    }

    void LoadVoiceBanks()
    {
        foreach (VoiceEvent ev in System.Enum.GetValues(typeof(VoiceEvent)))
            banks[ev] = new List<AudioClip>();

        var clips = Resources.LoadAll<AudioClip>("Voices");
        if (clips == null || clips.Length == 0) return;

        for (int i = 0; i < clips.Length; i++)
        {
            var clip = clips[i];
            if (clip == null) continue;
            string n = clip.name.ToLowerInvariant();

            if (n.StartsWith("shield_break") || n.StartsWith("shieldbreak")) banks[VoiceEvent.ShieldBreak].Add(clip);
            else if (n.StartsWith("start")) banks[VoiceEvent.Start].Add(clip);
            else if (n.StartsWith("coin")) banks[VoiceEvent.Coin].Add(clip);
            else if (n.StartsWith("boost")) banks[VoiceEvent.Boost].Add(clip);
            else if (n.StartsWith("shield")) banks[VoiceEvent.Shield].Add(clip);
            else if (n.StartsWith("magnet")) banks[VoiceEvent.Magnet].Add(clip);
            else if (n.StartsWith("milestone")) banks[VoiceEvent.Milestone].Add(clip);
            else if (n.StartsWith("fail") || n.StartsWith("dead") || n.StartsWith("gameover")) banks[VoiceEvent.Fail].Add(clip);
        }
        Debug.Log(string.Format(
            "[RunnerVoice] 已加载 {0} 条语音 (start={1}, coin={2}, boost={3}, shield={4}, magnet={5}, break={6}, milestone={7}, fail={8})",
            clips.Length,
            banks[VoiceEvent.Start].Count,
            banks[VoiceEvent.Coin].Count,
            banks[VoiceEvent.Boost].Count,
            banks[VoiceEvent.Shield].Count,
            banks[VoiceEvent.Magnet].Count,
            banks[VoiceEvent.ShieldBreak].Count,
            banks[VoiceEvent.Milestone].Count,
            banks[VoiceEvent.Fail].Count));
    }

    public void PlayStart() => TryPlay(VoiceEvent.Start, priority: 2, minGap: 0.5f, delay: 0.05f);
    public void PlayBoost() => TryPlay(VoiceEvent.Boost, priority: 3, minGap: 1.4f);
    public void PlayShield() => TryPlay(VoiceEvent.Shield, priority: 2, minGap: 1.4f);
    public void PlayMagnet() => TryPlay(VoiceEvent.Magnet, priority: 2, minGap: 1.4f);
    public void PlayShieldBreak() => TryPlay(VoiceEvent.ShieldBreak, priority: 3, minGap: 0.6f);
    public void PlayMilestone() => TryPlay(VoiceEvent.Milestone, priority: 2, minGap: 1.8f);
    public void PlayFail() => TryPlay(VoiceEvent.Fail, priority: 5, minGap: 0f, delay: 0.05f);

    /// <summary>吃米饭连击语音：带 14 秒冷却，只在较高连击节点俏皮触发，绝不吵闹。</summary>
    public void PlayCoinIfReady(int combo)
    {
        if (Time.unscaledTime - lastCoinVoiceTime < 14.0f) return;
        if (combo == 5 || (combo >= 12 && combo % 12 == 0))
        {
            if (TryPlay(VoiceEvent.Coin, priority: 1, minGap: 3.0f))
                lastCoinVoiceTime = Time.unscaledTime;
        }
    }

    bool TryPlay(VoiceEvent ev, int priority, float minGap, float delay = 0f)
    {
        if (RunnerAudio.Instance != null && RunnerAudio.Instance.muted) return false;
        if (voiceSource == null) return false;
        if (!banks.TryGetValue(ev, out var list) || list.Count == 0) return false;

        float now = Time.unscaledTime;
        bool isPlaying = voiceSource.isPlaying;

        // 正在说话时，只有更高优先级（如失败、破盾、冲刺）才打断
        if (isPlaying && priority <= currentPriority) return false;
        if (!isPlaying && priority < 4 && (now - lastAnyVoiceTime) < minGap) return false;

        int idx = PickIndex(ev, list.Count);
        var clip = list[idx];
        if (clip == null) return false;

        voiceSource.Stop();
        voiceSource.clip = clip;
        voiceSource.volume = voiceVolume;
        if (delay > 0.001f) voiceSource.PlayDelayed(delay);
        else voiceSource.Play();

        currentPriority = priority;
        lastAnyVoiceTime = now;
        return true;
    }

    int PickIndex(VoiceEvent ev, int count)
    {
        if (count <= 1) return 0;
        lastPlayedIndex.TryGetValue(ev, out int prev);
        int idx = Random.Range(0, count);
        if (idx == prev) idx = (idx + 1) % count;
        lastPlayedIndex[ev] = idx;
        return idx;
    }
}
