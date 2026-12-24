using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 타이틀 배경음: 처음 한 번 서서히 커지고, 곡이 끝나면 BgmCatalog.titleLoopDelay초 쉬었다가 반복
public class BGM_FadeIn : MonoBehaviour
{
    public AudioSource audioSource;
    public float maxVolume;
    public double fadeInSeconds;
    private bool isFadeIn = true;
    private double fadeDeltaTime = 0;
    private float endedAt = -1f;                             // 실제 소리가 끝난 시각 (재생 중이면 -1)
    private float lastTime;                                  // 마지막으로 재생 중이던 위치(초)

    // 시작 시점에서 호출됨
    public void Start()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.volume = 0f;
        BgmCatalog.Instance.title.Play(audioSource);
    }

    // 매 프레임마다 호출됨
    private void Update()
    {
        if (isFadeIn)
        {
            fadeDeltaTime += Time.deltaTime;
            if (fadeDeltaTime >= fadeInSeconds)
            {
                fadeDeltaTime = fadeInSeconds;
                isFadeIn = false;
            }
            float volume = (float)(fadeDeltaTime / fadeInSeconds) * maxVolume; // 최대 음량을 곱해서 설정
            audioSource.volume = volume;
        }
        UpdateLoop();
    }

    private void UpdateLoop()
    {
        BgmCatalog catalog = BgmCatalog.Instance;
        BgmCatalog.Track track = catalog.title;
        if (endedAt >= 0f)
        {
            if (Time.unscaledTime - endedAt < catalog.titleLoopDelay)
                return;
            endedAt = -1f;
            lastTime = 0f;
            track.Play(audioSource);
            return;
        }
        if (audioSource.isPlaying) lastTime = audioSource.time;
        if (track.Ended(audioSource) || (!audioSource.isPlaying && lastTime >= track.End - 1f))
        {
            audioSource.Stop();
            endedAt = Time.unscaledTime;
        }
    }
}
