using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    [Header("# Checking Is Playing")]
    public GameObject Need_GameResult_Obj;
    public GameObject Need_Player_Obj;
    [Header("# BGM (곡 목록은 Resources/BgmCatalog)")]
    public float bgmVolume;
    [HideInInspector] public AudioSource bgmPlayer;          // 전투 배경음 (밤·설정 창 먹먹한 필터가 붙음)
    [HideInInspector] public AudioSource resultBgmPlayer;    // 승리·패배 배경음 (필터 없음)
    AudioHighPassFilter bgmEffect;
    // BGM 마지막 재생곡을 체크하기 위한 값
    [HideInInspector] public int LastIndex = -1;
    private const float BgmEndDelay = 0.5f;     // 곡 중간에 멈춘 것을 끝난 것으로 판단하기까지의 시간(초). 정상적인 곡 전환에는 쓰지 않음
    private float bgmSilentSince = -1f;         // BGM이 멈춘 것을 처음 확인한 시각
    private float lastBgmTime;                  // 마지막으로 재생 중이던 위치(초)
    [NonSerialized] public float bgmDuck = 1f;  // 전투 배경음에만 곱하는 크기 (밤, DayNightCycle이 정함)
    private bool resultPlaying;                 // 승리·패배 배경음으로 넘어감 (전투 배경음을 다시 틀지 않음)

    [Header("# SFX (클립 목록은 Resources/SfxCatalog)")]
    public float sfxVolume;
    public int channels;
    public AudioSource[] sfxPlayers;
    int channelIndex;

    [Header("# SFX 중첩 (같은 때 여러 소리가 겹쳐도 커지지 않게)")]
    public bool sfxLimit = true;
    [Min(0f)] public float sfxSameGap = 0.04f;               // 같은 소리가 이 시간(초) 안에 또 나면 하나로 침
    [Min(0.05f)] public float sfxSameWindow = 0.35f;         // 같은 소리가 이 시간 안에 이어지면 뒤의 것을 점점 작게
    [Range(0.1f, 1f)] public float sfxSameDecay = 0.75f;     // 이어질 때마다 곱하는 크기
    [Range(0f, 1f)] public float sfxSameMin = 0.35f;         // 가장 작아지는 크기
    [Min(1f)] public float sfxFullVoices = 2.5f;             // 겹친 소리의 세기 합이 이 개수를 넘으면 전체를 낮춰 합을 유지
    [Min(0.1f)] public float sfxDuckRelease = 3f;            // 낮춘 크기가 돌아오는 빠르기 (초당)

    private struct Voice { public AudioClip clip; public int slot; public float start, end, busy, scale; }   // busy: 이때까지 '재생 중'으로 셈
    private readonly List<Voice> voices = new List<Voice>();
    public float SfxDuck { get; private set; } = 1f;         // 확인용: 지금 효과음 전체에 곱하는 크기
    public int SfxMerged { get; private set; }               // 확인용: 하나로 친 소리 수
    public int SfxCapped { get; private set; }               // 확인용: 동시 재생 제한에 걸려 내지 않은 수
    public int SfxPeak { get; private set; }                 // 확인용: 같은 효과음이 동시에 난 최대 개수
    public static event Action<Sfx, float, float> Played;    // 확인용: 실제로 낸 효과음 (이름, 높이, 크기)

    // 높이를 바꾸는 소리 전용 재생기: 한 재생기에서 한 소리만 내어, 바꾼 높이가 다른 소리에 남지 않음
    private AudioSource[] pitchPlayers;
    private float[] pitchScales;                             // 재생기마다 지금 소리의 크기 배율
    private float[] pitchStarts;

    public enum Sfx { 
        Enemy_Dead = 0,
        Enemy_Hit = 3, 
        Player_LevelUp = 6, 
        Weapon_Melee = 8,
        Select = 11,
        Weapon_Range = 12,
        NyanEaster = 16,
        Weapon_Sniper = 17,
        Weapon_GreatSword = 20,
        Weapon_ChargeMod = 23,
        Anj_FireShoot,
        Anj_Rock,
        Anj_Blade,
        Anj_DashYelling,
        Anj_Dash,
        Anj_Landing,
        Anj_Dead,
        Anj_Jump,
        Exe_Get,
        Player_hit,
        // 행동 피드백
        Chest_Appear = 40,
        Chest_Open,
        Card_Hover,
        Card_Confirm,
        Shop_Fail,
        Build_Tick,
        Base_Hit,
        Base_LowHp,
        Night_Start = 49,
        Morning_Start,
        // 소리가 없던 순간
        Shield_Break = 60,
        Chain_Lightning,
        Launch_Land,
        Nest_Hit,
        Quest_Success,
        Quest_Fail,
        Base_Fall,
        Mini_Appear,
        Big_Dead,
        Camp_Withdraw
    }

    private void Awake()
    {
        bgmPlayer = GetComponent<AudioSource>();
        instance = this;
        Init();
    }

    private void Init()
    {
        // BGM Player 생성
        GameObject bgmObject = new GameObject("BgmPlayer");
        bgmObject.transform.parent = transform;
        bgmPlayer = bgmObject.AddComponent<AudioSource>();
        bgmPlayer.playOnAwake = false;
        bgmPlayer.loop = false;
        bgmPlayer.volume = bgmVolume;
        bgmEffect = Camera.main.GetComponent<AudioHighPassFilter>();

        // 승리·패배 BGM Player 생성
        GameObject resultObject = new GameObject("Result_BgmPlayer");
        resultObject.transform.parent = transform;
        resultBgmPlayer = resultObject.AddComponent<AudioSource>();
        resultBgmPlayer.playOnAwake = false;
        resultBgmPlayer.loop = false;
        resultBgmPlayer.bypassListenerEffects = true;       // 카메라에 붙은 필터(레벨업 창)도 적용하지 않음
        resultBgmPlayer.volume = bgmVolume;

        // SFX Player 생성
        GameObject sfxObject = new GameObject("SfxPlayer");
        sfxObject.transform.parent = transform;
        sfxPlayers = new AudioSource[channels];

        for (int index = 0; index < sfxPlayers.Length; index++)
        {
            sfxPlayers[index] = sfxObject.AddComponent<AudioSource>();
            sfxPlayers[index].playOnAwake = false;
            sfxPlayers[index].bypassListenerEffects = true;
            sfxPlayers[index].volume = sfxVolume;
        }

        int pitchCount = SfxCatalog.Instance.pitchChannels;
        pitchPlayers = new AudioSource[pitchCount];
        pitchScales = new float[pitchCount];
        pitchStarts = new float[pitchCount];
        for (int index = 0; index < pitchCount; index++)
        {
            pitchPlayers[index] = sfxObject.AddComponent<AudioSource>();
            pitchPlayers[index].playOnAwake = false;
            pitchPlayers[index].bypassListenerEffects = true;
        }

        // 모든 오디오 클립 미리 로드
        BgmCatalog catalog = BgmCatalog.Instance;
        foreach (BgmCatalog.Track track in catalog.battle)
        {
            if (track.clip != null) track.clip.LoadAudioData();
        }
        if (catalog.boss.clip != null) catalog.boss.clip.LoadAudioData();
        if (catalog.win.clip != null) catalog.win.clip.LoadAudioData();
        if (catalog.lose.clip != null) catalog.lose.clip.LoadAudioData();
    }

    // 최종 보스전 배경음: 전투곡을 줄여 끄고, 보스 곡을 서서히 키운 뒤 이 곡만 반복 (승리·패배 곡이 나오거나 새 판이 시작되면 끝)
    private bool bossBgm;
    private float bgmFade = 1f;                              // 전투 배경음에만 곱하는 크기 (곡이 바뀔 때)
    public bool BossBgm => bossBgm;                          // 확인용
    public float BgmFade => bgmFade;

    private void OnEnable() { DayNightCycle.BossStarted += PlayBossBgm; }
    private void OnDisable() { DayNightCycle.BossStarted -= PlayBossBgm; }

    public void PlayBossBgm()
    {
        if (resultPlaying || bossBgm || BgmCatalog.Instance.boss.clip == null) return;
        bossBgm = true;
    }

    private void UpdateBossBgm()
    {
        BgmCatalog catalog = BgmCatalog.Instance;
        if (bgmPlayer.clip != catalog.boss.clip)
        {
            bgmFade = Mathf.MoveTowards(bgmFade, 0f, Time.unscaledDeltaTime / catalog.bossFadeOut);
            if (bgmFade <= 0f) StartBossTrack();
        }
        else
        {
            bgmFade = Mathf.MoveTowards(bgmFade, 1f, Time.unscaledDeltaTime / catalog.bossFadeIn);
            if (TrackFinished(catalog.boss)) StartBossTrack();
        }
        ApplyBgmVolume();
    }

    private void StartBossTrack()
    {
        lastBgmTime = 0f;
        bgmSilentSince = -1f;
        BgmCatalog.Instance.boss.Play(bgmPlayer);
    }

    private void ClearBossBgm()
    {
        bossBgm = false;
        bgmFade = 1f;
    }

    // 배경음 잠깐 멈춤 (되감기): 테이프가 멈추듯 늘어지며 멈췄다가, 풀면 멈춘 자리부터 제 빠르기로 돌아옴
    private bool bgmHeld;
    private float bgmPitchSpeed;                             // 초당 빠르기 변화
    public bool BgmHeld => bgmHeld;                          // 확인용

    public void HoldBgm(float stopTime)
    {
        if (resultPlaying) return;
        bgmHeld = true;
        bgmPitchSpeed = 1f / Mathf.Max(0.01f, stopTime);
    }

    public void ReleaseBgm(float resumeTime)
    {
        if (!bgmHeld) return;
        bgmHeld = false;
        bgmPitchSpeed = 1f / Mathf.Max(0.01f, resumeTime);
        if (!resultPlaying) bgmPlayer.UnPause();
    }

    private void UpdateHold()
    {
        if (bgmHeld)
        {
            if (!bgmPlayer.isPlaying) return;
            bgmPlayer.pitch = Mathf.MoveTowards(bgmPlayer.pitch, 0f, bgmPitchSpeed * Time.unscaledDeltaTime);
            if (bgmPlayer.pitch <= 0.01f) bgmPlayer.Pause();
        }
        else if (bgmPlayer.pitch < 1f)
            bgmPlayer.pitch = Mathf.MoveTowards(bgmPlayer.pitch, 1f, bgmPitchSpeed * Time.unscaledDeltaTime);
    }

    private void ClearHold()
    {
        bgmHeld = false;
        bgmPlayer.pitch = 1f;
    }

    public void PlayBgm(bool isPlay)
    {
        ClearHold();
        ClearBossBgm();
        if (isPlay)
        {
            resultPlaying = false;
            resultBgmPlayer.Stop();
            RandomPlay();
        }
        else 
        {
            bgmPlayer.Stop();
        }
    }

    // 승리·패배 배경음: 전투 배경음을 먼저 끄고 한 번만 재생 (끝나면 다시 틀지 않음)
    public void PlayResultBgm(bool win)
    {
        resultPlaying = true;
        ClearHold();
        ClearBossBgm();
        bgmPlayer.Stop();
        BgmCatalog.Track track = win ? BgmCatalog.Instance.win : BgmCatalog.Instance.lose;
        track.Play(resultBgmPlayer);
        ApplyBgmVolume();
    }

    public void EffectBgm(bool isPlay)
    {
        bgmEffect.enabled = isPlay;
    }

    // 겹침 계산: 새로 낼 소리의 크기 (0이면 방금 난 같은 소리와 하나로 치고 내지 않음)
    // slot: 효과음 이름 번호 (-1 = 이름 없이 클립만), gap·min: 0보다 작으면 기본값 (sfxSameGap, sfxSameMin)
    private float NextVoice(AudioClip clip, float volumeScale, float length, int slot = -1, float gap = -1f, float min = -1f)
    {
        SfxCatalog catalog = SfxCatalog.Instance;
        if (gap < 0f) gap = sfxSameGap;
        if (min < 0f) min = sfxSameMin;
        float now = Time.unscaledTime;
        int same = 0, busy = 0;
        for (int i = voices.Count - 1; i >= 0; i--)
        {
            Voice v = voices[i];
            if (now >= v.end) { voices.RemoveAt(i); continue; }
            if ((v.clip == clip || (slot >= 0 && v.slot == slot)) && now < v.busy) busy++;
            if (v.clip != clip || !sfxLimit) continue;
            if (now - v.start < gap && v.scale >= volumeScale * min) { SfxMerged++; return 0f; }
            if (now - v.start < sfxSameWindow) same++;
        }
        if (busy >= catalog.sfxMaxVoices) { SfxCapped++; return 0f; }
        SfxPeak = Mathf.Max(SfxPeak, busy + 1);
        float scale = volumeScale * Mathf.Max(min, Mathf.Pow(sfxSameDecay, same));
        voices.Add(new Voice { clip = clip, slot = slot, start = now, end = now + length, busy = now + Mathf.Min(catalog.sfxVoiceTime, length), scale = scale });
        UpdateDuck();
        Remember(slot, clip);
        return scale;
    }

    // 서로 다른 소리가 겹치면 세기(크기의 제곱)가 더해짐 → 합이 sfxFullVoices를 넘는 만큼 전체를 낮춤. 낮출 때는 바로, 돌아올 때는 서서히
    private void UpdateDuck()
    {
        float now = Time.unscaledTime, power = 0f;
        for (int i = voices.Count - 1; i >= 0; i--)
        {
            if (now >= voices[i].end) voices.RemoveAt(i);
            else power += voices[i].scale * voices[i].scale;
        }
        float want = sfxLimit && power > sfxFullVoices ? Mathf.Sqrt(sfxFullVoices / power) : 1f;
        SfxDuck = want < SfxDuck ? want : Mathf.MoveTowards(SfxDuck, want, sfxDuckRelease * Time.unscaledDeltaTime);
        ApplySfxVolume();
    }

    public void ApplySfxVolume()
    {
        if (sfxPlayers == null) return;
        foreach (AudioSource s in sfxPlayers) if (s != null) s.volume = sfxVolume * SfxDuck;
        for (int i = 0; pitchPlayers != null && i < pitchPlayers.Length; i++)
            if (pitchPlayers[i] != null) pitchPlayers[i].volume = sfxVolume * SfxDuck * pitchScales[i];
    }

    // 배경음 크기 = 설정 음량 x 곡별 배율 x (전투 배경음만) 밤 배율 x 시간 정지 배율
    public void ApplyBgmVolume()
    {
        BgmCatalog catalog = BgmCatalog.Instance;
        if (bgmPlayer != null) bgmPlayer.volume = bgmVolume * catalog.VolumeOf(bgmPlayer) * bgmDuck * bgmFade;
        if (resultBgmPlayer != null) resultBgmPlayer.volume = bgmVolume * catalog.VolumeOf(resultBgmPlayer);
    }

    // 인스펙터에서 직접 지정한 효과음을 현재 SFX 볼륨으로 재생
    public void PlayClip(AudioClip clip)
    {
        PlayClip(clip, 1f);
    }

    // volumeScale: 현재 SFX 볼륨에 곱하는 크기
    public void PlayClip(AudioClip clip, float volumeScale)
    {
        if (clip == null) return;
        float scale = NextVoice(clip, volumeScale * SfxCatalog.Instance.Gain(clip), clip.length);
        if (scale > 0f) sfxPlayers[channelIndex].PlayOneShot(clip, scale);
    }

    // 중간 위치부터 재생 (파일 앞부분 무음 건너뛰기용, 효과음 볼륨 적용)
    public void PlayClipFrom(AudioClip clip, float startTime)
    {
        if (clip == null)
            return;
        if (startTime <= 0f || startTime >= clip.length)
        {
            PlayClip(clip);
            return;
        }
        float scale = NextVoice(clip, SfxCatalog.Instance.Gain(clip), clip.length - startTime);
        if (scale <= 0f) return;
        AudioSource src = new GameObject("Sfx From " + clip.name).AddComponent<AudioSource>();
        src.transform.SetParent(transform, false);
        src.playOnAwake = false;
        src.bypassListenerEffects = true;
        src.volume = sfxVolume * scale * SfxDuck;
        src.clip = clip;
        src.time = startTime;
        src.Play();
        Destroy(src.gameObject, clip.length - startTime + 0.1f);
    }

    // 테스트 모드 '소리' 갈래에서 듣기: 게임에서 나는 크기 그대로, 앞에 듣던 소리는 끊음 (겹침 제한은 적용 안 함)
    private AudioSource previewPlayer;
    public void PreviewSfx(AudioClip clip, float volumeScale, float pitch, float startTime)
    {
        if (clip == null) return;
        if (previewPlayer == null)
        {
            previewPlayer = new GameObject("Sfx Preview").AddComponent<AudioSource>();
            previewPlayer.transform.SetParent(transform, false);
            previewPlayer.playOnAwake = false;
            previewPlayer.bypassListenerEffects = true;
        }
        previewPlayer.Stop();
        previewPlayer.clip = clip;
        previewPlayer.volume = sfxVolume * volumeScale;
        previewPlayer.pitch = pitch;
        previewPlayer.time = startTime < clip.length ? startTime : 0f;
        previewPlayer.Play();
    }

    // 테스트 모드: 방금 난 효과음 (새것이 앞, 같은 소리는 한 줄. slot이 -1이면 이름 칸이 아닌 소리)
    public struct Heard { public int slot; public AudioClip clip; public float time; }
    public readonly List<Heard> Recent = new List<Heard>();
    private void Remember(int slot, AudioClip clip)
    {
        if (!TestMode.IsActive) return;
        for (int i = 0; i < Recent.Count; i++)
            if (slot >= 0 ? Recent[i].slot == slot : Recent[i].slot < 0 && Recent[i].clip == clip) { Recent.RemoveAt(i); break; }
        Recent.Insert(0, new Heard { slot = slot, clip = clip, time = Time.unscaledTime });
        if (Recent.Count > 12) Recent.RemoveAt(12);
    }

    // 이름 있는 칸의 효과음 (볼륨·높이 범위 적용). pitch가 0보다 크면 그 높이로. 합쳐지거나 개수 제한에 걸려 안 났으면 false
    private bool PlaySlot(Sfx sfx, AudioClip clip = null, float pitch = 0f, float gap = -1f, float min = -1f)
    {
        SfxCatalog.Slot slot = SfxCatalog.Instance.Find(sfx);
        if (slot == null) return false;
        float volume = clip == null ? slot.volume : slot.volume * SfxCatalog.Instance.Gain(clip);
        if (clip == null)
        {
            clip = slot.Pick();
            if (slot.neverMerge && JustPlayed(clip))
                foreach (AudioClip other in slot.clips) if (!JustPlayed(other)) { clip = other; break; }
        }
        if (clip == null) return false;
        if (pitch <= 0f) pitch = slot.pitchMin == slot.pitchMax ? slot.pitchMin : Random.Range(slot.pitchMin, slot.pitchMax);
        float scale = NextVoice(clip, volume, clip.length / pitch, (int)sfx, gap, min);
        if (scale <= 0f) return false;
        if (Mathf.Approximately(pitch, 1f)) sfxPlayers[channelIndex].PlayOneShot(clip, scale);
        else PlayPitched(clip, scale, pitch);
        Played?.Invoke(sfx, pitch, scale);
        return true;
    }

    // sfxSameGap 안에 난 클립인지 (또 내면 하나로 합쳐짐)
    private bool JustPlayed(AudioClip clip)
    {
        foreach (Voice v in voices) if (v.clip == clip && Time.unscaledTime - v.start < sfxSameGap) return true;
        return false;
    }

    // 쉬고 있는 전용 재생기로 (없으면 가장 오래된 소리를 끊고)
    private void PlayPitched(AudioClip clip, float scale, float pitch)
    {
        int use = 0;
        for (int i = 0; i < pitchPlayers.Length; i++)
        {
            if (!pitchPlayers[i].isPlaying) { use = i; break; }
            if (pitchStarts[i] < pitchStarts[use]) use = i;
        }
        pitchScales[use] = scale;
        pitchStarts[use] = Time.unscaledTime;
        AudioSource s = pitchPlayers[use];
        s.volume = sfxVolume * SfxDuck * scale;
        s.pitch = pitch;
        s.clip = clip;
        s.Play();
    }

    // 코인·경험치 획득음: 이어서 주울수록 도레미로 높아지고, pickupComboReset초 쉬면 처음 음으로
    // 실제로 난 소리만 한 칸씩 셈 (한꺼번에 주워 합쳐진 것까지 세면 바로 끝 음에 붙어 높아지는 것이 안 들림)
    // 간격(pickupSameGap)보다 빨리 주운 것은 pickupQueue개까지 기다렸다가 이어서 냄
    private int pickupCombo, pickupWaiting;
    private float lastPickupSound = -10f;
    private AudioClip pickupWaitClip;
    private float lastPickup = -10f;
    public float PickupPitch { get; private set; } = 1f;     // 확인용: 마지막 획득음 높이

    // clip: 비우면 Exe_Get 칸의 클립
    public void PlayPickup(AudioClip clip = null)
    {
        SfxCatalog c = SfxCatalog.Instance;
        if (Time.unscaledTime - lastPickup >= c.pickupComboReset) pickupCombo = 0;
        lastPickup = Time.unscaledTime;
        if (Time.unscaledTime - lastPickupSound >= c.pickupSameGap && pickupWaiting == 0) PlayPickupStep(clip);
        else if (pickupWaiting < c.pickupQueue) { pickupWaiting++; pickupWaitClip = clip; }
    }

    private bool PlayPickupStep(AudioClip clip)
    {
        SfxCatalog c = SfxCatalog.Instance;
        float pitch = c.PickupPitch(pickupCombo);
        lastPickupSound = Time.unscaledTime;
        if (!PlaySlot(Sfx.Exe_Get, clip, pitch, 0f, c.pickupMinVolume)) return false;   // 동시 개수 제한에 걸림
        PickupPitch = pitch;
        pickupCombo++;
        return true;
    }

    private void UpdatePickup()
    {
        if (pickupWaiting <= 0 || Time.unscaledTime - lastPickupSound < SfxCatalog.Instance.pickupSameGap) return;
        lastPickup = Time.unscaledTime;
        if (PlayPickupStep(pickupWaitClip)) pickupWaiting--;
    }

    // delay초(실제 시간) 뒤에 재생: 같은 순간에 나는 다른 소리와 겹치지 않게
    public void PlaySfxLater(Sfx sfx, float delay)
    {
        StartCoroutine(PlayLater(sfx, delay));
    }

    private System.Collections.IEnumerator PlayLater(Sfx sfx, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        PlaySlot(sfx);
    }

    // 빈 채널이 없어도 누락되지 않아야 하는 효과음 재생
    public void PlaySfxPriority(Sfx sfx)
    {
        PlaySlot(sfx);
    }

    public void PlaySfx(Sfx sfx)
    {
        if (TimeStop.MuteHits && sfx == Sfx.Enemy_Hit) return;   // 시간 정지가 풀릴 때 쌓인 타격은 대상마다 한 번만
        for (int index = 0; index < sfxPlayers.Length; index++)
        {
            int loopIndex = (index + channelIndex) % sfxPlayers.Length;

            if (sfxPlayers[loopIndex].isPlaying)
                continue;

            channelIndex = loopIndex;
            PlaySlot(sfx);
            break;
        }
    }
    
    public void Update()
    {
        UpdateDuck();
        UpdateHold();
        UpdatePickup();
        if (bgmHeld) return;                                 // 멈춰 둔 동안 다음 곡으로 넘어가지 않게
        if (bossBgm && !resultPlaying)
        {
            UpdateBossBgm();
            return;
        }
        // Player가 On이고, GameResult가 OFF면 게임진행중이니 다시 랜덤 노래 재생
        if (!resultPlaying
            && Need_GameResult_Obj.gameObject.activeInHierarchy == false
            && Need_Player_Obj.gameObject.activeInHierarchy == true
            && HasBgmFinished())
        {
            RandomPlay();
        }
    }

    // 실제 소리가 끝나는 때(Track.end)에 도달하면 바로 끝난 것으로 판단해 다음 곡으로 넘어감
    // 창 전환 후 돌아온 직후에는 isPlaying이 잠시 false일 수 있으므로, 일정 시간 계속 멈춰 있을 때만 곡이 끝난 것으로 판단
    private bool HasBgmFinished()
    {
        return TrackFinished(LastIndex >= 0 ? BgmCatalog.Instance.battle[LastIndex] : null);
    }

    private bool TrackFinished(BgmCatalog.Track track)
    {
        if (bgmPlayer.isPlaying)
        {
            bgmSilentSince = -1f;
            lastBgmTime = bgmPlayer.time;
            return track != null && track.Ended(bgmPlayer);
        }

        // 화면이 오래 멈춘 사이 파일 끝까지 재생된 경우: 기다리지 않고 바로 다음 곡
        if (track != null && lastBgmTime >= track.End - 1f)
            return true;

        if (bgmSilentSince < 0f)
        {
            bgmSilentSince = Time.unscaledTime;
            return false;
        }

        return Time.unscaledTime - bgmSilentSince >= BgmEndDelay;
    }

    // 노래 랜덤재생 함수
    public void RandomPlay()
    {
        BgmCatalog.Track[] tracks = BgmCatalog.Instance.battle;
        int RanNum = Random.Range(0, tracks.Length);

        while (RanNum == LastIndex && tracks.Length > 1)
        {
            RanNum = Random.Range(0, tracks.Length);
        }

        LastIndex = RanNum;
        lastBgmTime = 0f;
        bgmSilentSince = -1f;
        tracks[RanNum].Play(bgmPlayer);
        ApplyBgmVolume();
    }
}