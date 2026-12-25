using UnityEngine;

// 배경음 목록 (Resources/BgmCatalog): 전투·최종 보스전·승리·패배·타이틀 곡과 곡마다 실제 소리가 나는 구간
// - 파일 앞뒤의 무음은 mp3를 자르지 않고 start ~ end 구간만 재생해서 건너뜀
// - 곡을 바꾸면 start·end도 새 곡에 맞게 바꿔야 함 (end가 0이면 파일 끝까지)
[CreateAssetMenu(fileName = "BgmCatalog", menuName = "MonNyang/BGM 목록")]
public class BgmCatalog : ScriptableObject
{
    [System.Serializable]
    public class Track
    {
        public AudioClip clip;
        [Min(0f)] public float start;                        // 실제 소리가 시작되는 때 (초)
        [Min(0f)] public float end;                          // 실제 소리가 끝나는 때 (초, 0 = 파일 끝)
        [Range(0f, 1f)] public float volume = 1f;            // 곡마다 체감 음량(LUFS)을 맞추는 배율 (가장 조용한 전투 2번 곡 = 1)

        public float End => clip == null ? 0f : end > start ? Mathf.Min(end, clip.length) : clip.length;

        public void Play(AudioSource source)
        {
            if (clip == null) return;
            source.loop = false;
            source.clip = clip;
            source.time = Mathf.Min(start, clip.length * 0.5f);
            source.Play();
        }

        // 실제 소리가 끝나는 때에 도달했는지
        public bool Ended(AudioSource source) => source.clip == clip && source.time >= End;
    }

    [Header("# 전투 (무작위, 같은 곡 연속 없음)")]
    public Track[] battle;
    [Header("# 최종 보스전 (보스가 나오면 전투곡이 줄어든 뒤 서서히 커지고, 끝까지 가면 처음부터 반복)")]
    public Track boss;
    [Min(0.01f)] public float bossFadeOut = 1.2f;            // 전투곡이 줄어드는 시간 (초)
    [Min(0.01f)] public float bossFadeIn = 4f;               // 보스 곡이 서서히 커지는 시간 (초)
    [Header("# 승리 / 패배 (한 번만 재생)")]
    public Track win;
    public Track lose;
    [Header("# 타이틀 (끝나면 기다렸다가 반복)")]
    public Track title;
    [Min(0f)] public float titleLoopDelay = 3f;              // 실제 소리가 끝난 때부터 다시 시작할 때까지 (초)

    private static BgmCatalog instance;
    // 지금 source에 걸린 곡의 음량 배율
    public float VolumeOf(AudioSource source)
    {
        AudioClip c = source != null ? source.clip : null;
        if (c == null) return 1f;
        foreach (Track t in battle) if (t.clip == c) return t.volume;
        if (boss.clip == c) return boss.volume;
        return win.clip == c ? win.volume : lose.clip == c ? lose.volume : title.clip == c ? title.volume : 1f;
    }

    public static BgmCatalog Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<BgmCatalog>("BgmCatalog");
            return instance;
        }
    }
}
