using UnityEngine;

// 효과음 목록 (Resources/SfxCatalog): 이름 있는 칸마다 클립(여러 개면 무작위)·볼륨·높이 범위
// - 재생은 AudioManager.PlaySfx(이름). 칸을 비우면 소리가 나지 않음
// - RunConfig, TurretConfig, GimmickCatalog 등에 따로 연결된 효과음은 그 에셋에 그대로 있음 (전체 목록은 Docs/SFX_LIST.md)
[CreateAssetMenu(fileName = "SfxCatalog", menuName = "MonNyang/효과음 목록")]
public class SfxCatalog : ScriptableObject
{
    [System.Serializable]
    public class Slot
    {
        public string name;                                  // 인스펙터 표시용 이름
        public AudioManager.Sfx id;
        public AudioClip[] clips;                            // 여러 개면 무작위
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.5f, 2f)] public float pitchMin = 1f;        // 높이 범위 (둘 다 1이면 원래 높이)
        [Range(0.5f, 2f)] public float pitchMax = 1f;

        public bool neverMerge;                              // 켜면 방금 난 클립과 하나로 합쳐질 때 다른 클립을 골라 냄 (연속 공격음이 빠지지 않게, 클립이 2종 이상일 때)

        public AudioClip Pick()
        {
            return clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
        }
    }

    [Header("# 동시 재생 제한 (같은 효과음)")]
    [Min(1)] public int sfxMaxVoices = 4;                    // 같은 효과음이 동시에 나는 최대 개수
    [Min(0.05f)] public float sfxVoiceTime = 0.4f;           // 시작 후 이 시간(초)까지만 '재생 중'으로 셈 (더 짧은 소리는 그 길이)
    [Min(1)] public int pitchChannels = 16;                  // 높이를 바꾸는 소리 전용 재생기 수

    [Header("# 코인·경험치 연속 획득")]
    public int[] pickupScale = { 0, 2, 4, 5, 7, 9, 11, 12 };  // 이어서 주울 때 한 칸씩 올라가는 음 (반음 단위: 도레미파솔라시도). 끝까지 가면 마지막 음 유지, 최대는 Exe_Get 칸의 pitchMax
    [Min(0f)] public float pickupComboReset = 1.2f;          // 이 시간(초) 쉬면 처음 음으로
    [Min(0f)] public float pickupSameGap = 0.07f;            // 획득음끼리 하나로 합치는 간격(초)
    [Min(0)] public int pickupQueue = 5;                     // 한꺼번에 주웠을 때 pickupSameGap 간격으로 이어서 낼 최대 개수 (0이면 하나로 합침)
    [Range(0f, 1f)] public float pickupMinVolume = 0.6f;     // 이어질 때 가장 작아지는 크기

    [Header("# 파일별 크기 보정")]
    public ClipGain[] clipGains = new ClipGain[0];           // 이름 칸이 아니라 설정 에셋에 바로 연결된 효과음의 크기 (목록에 없으면 1)

    [Header("# 효과음 칸")]
    public Slot[] slots = new Slot[0];

    [System.Serializable]
    public class ClipGain
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float gain = 1f;
    }

    public float Gain(AudioClip clip)
    {
        foreach (ClipGain g in clipGains) if (g.clip == clip) return g.gain;
        return 1f;
    }

    // 이어서 주운 횟수(0부터)에 해당하는 소리 높이
    public float PickupPitch(int step)
    {
        Slot s = Find(AudioManager.Sfx.Exe_Get);
        if (s == null || pickupScale.Length == 0) return 1f;
        return Mathf.Min(s.pitchMax, Mathf.Pow(2f, pickupScale[Mathf.Clamp(step, 0, pickupScale.Length - 1)] / 12f));
    }

    public Slot Find(AudioManager.Sfx id)
    {
        foreach (Slot s in slots) if (s.id == id) return s;
        return null;
    }

    private static SfxCatalog instance;
    public static SfxCatalog Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<SfxCatalog>("SfxCatalog");
            return instance;
        }
    }
}
