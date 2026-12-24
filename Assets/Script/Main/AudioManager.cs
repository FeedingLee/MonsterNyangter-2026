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
    private bool resultPlaying;                 // 승리·패배 배경음으로 넘어감 (전투 배경음을 다시 틀지 않음)

    [Header("# SFX")]
    public AudioClip[] sfxClips;
    public float sfxVolume;
    public int channels;
    public AudioSource[] sfxPlayers;
    int channelIndex;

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
        if (catalog.win.clip != null) catalog.win.clip.LoadAudioData();
        if (catalog.lose.clip != null) catalog.lose.clip.LoadAudioData();
    }

    public void PlayBgm(bool isPlay)
    {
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
        bgmPlayer.Stop();
        BgmCatalog.Track track = win ? BgmCatalog.Instance.win : BgmCatalog.Instance.lose;
        track.Play(resultBgmPlayer);
    }

    public void EffectBgm(bool isPlay)
    {
        bgmEffect.enabled = isPlay;
    }

    // 인스펙터에서 직접 지정한 효과음을 현재 SFX 볼륨으로 재생
    public void PlayClip(AudioClip clip)
    {
        if (clip == null)
            return;

        sfxPlayers[channelIndex].PlayOneShot(clip);
    }

    // volumeScale: 현재 SFX 볼륨에 곱하는 크기
    public void PlayClip(AudioClip clip, float volumeScale)
    {
        if (clip != null) sfxPlayers[channelIndex].PlayOneShot(clip, volumeScale);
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
        AudioSource src = new GameObject("Sfx From " + clip.name).AddComponent<AudioSource>();
        src.transform.SetParent(transform, false);
        src.playOnAwake = false;
        src.bypassListenerEffects = true;
        src.volume = sfxVolume;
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
            sfxPlayers[loopIndex].clip = sfxClips[(int)sfx + ranIndex];
            sfxPlayers[loopIndex].Play();
            break;
        }
    }
    
    public void Update()
    {   // Player가 On이고, GameResult가 OFF면 게임진행중이니 다시 랜덤 노래 재생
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
        BgmCatalog.Track track = LastIndex >= 0 ? BgmCatalog.Instance.battle[LastIndex] : null;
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
    }
}