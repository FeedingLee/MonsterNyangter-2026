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

    [Header("# SFX")]
    public AudioClip[] sfxClips;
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

    private struct Voice { public AudioClip clip; public float start, end, scale; }
    private readonly List<Voice> voices = new List<Voice>();
    public float SfxDuck { get; private set; } = 1f;         // 확인용: 지금 효과음 전체에 곱하는 크기
    public int SfxMerged { get; private set; }               // 확인용: 하나로 친 소리 수

    public enum Sfx { 
        Enemy_Dead = 0,
        Enemy_Hit = 3, 
        Player_LevelUp = 6, 
        Game_Lose = 7, 
        Weapon_Melee = 8,
        Select = 11,
        Weapon_Range = 12,
        Game_Win = 15,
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
        Player_hit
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
    private float NextVoice(AudioClip clip, float volumeScale, float length)
    {
        if (!sfxLimit) return volumeScale;
        float now = Time.unscaledTime;
        int same = 0;
        for (int i = voices.Count - 1; i >= 0; i--)
        {
            Voice v = voices[i];
            if (now >= v.end) { voices.RemoveAt(i); continue; }
            if (v.clip != clip) continue;
            if (now - v.start < sfxSameGap && v.scale >= volumeScale * sfxSameMin) { SfxMerged++; return 0f; }
            if (now - v.start < sfxSameWindow) same++;
        }
        float scale = volumeScale * Mathf.Max(sfxSameMin, Mathf.Pow(sfxSameDecay, same));
        voices.Add(new Voice { clip = clip, start = now, end = now + length, scale = scale });
        UpdateDuck();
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
        float scale = NextVoice(clip, volumeScale, clip.length);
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
        float scale = NextVoice(clip, 1f, clip.length - startTime);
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

    // 빈 채널이 없어도 누락되지 않아야 하는 효과음 재생
    public void PlaySfxPriority(Sfx sfx)
    {
        PlayClip(sfxClips[(int)sfx]);
    }

    public void PlaySfx(Sfx sfx)
    {
        if (TimeStop.MuteHits && sfx == Sfx.Enemy_Hit) return;   // 시간 정지가 풀릴 때 쌓인 타격은 대상마다 한 번만
        for (int index = 0; index < sfxPlayers.Length; index++)
        {
            int loopIndex = (index + channelIndex) % sfxPlayers.Length;

            if (sfxPlayers[loopIndex].isPlaying)
                continue;

            int ranIndex = 0;
            if (sfx == Sfx.Enemy_Dead || sfx == Sfx.Enemy_Hit 
                || sfx == Sfx.Weapon_Melee || sfx == Sfx.Weapon_Range || sfx == Sfx.Weapon_Sniper || sfx == Sfx.Weapon_GreatSword)
            {
                ranIndex = Random.Range(0, 3);
            }

            channelIndex = loopIndex;
            PlayClip(sfxClips[(int)sfx + ranIndex]);
            break;
        }
    }
    
    public void Update()
    {
        UpdateDuck();
        UpdateHold();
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