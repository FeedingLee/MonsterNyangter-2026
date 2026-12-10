using UnityEngine;

// 보스 패턴 그림 모음 (보스 프리팹에 붙임, 메뉴 MonNyang > 보스 이펙트 에셋 설정으로 연결)
public class BossFxArt : MonoBehaviour
{
    [Header("직선 불길 (FireWall_1·2 시트)")]
    public Sprite[] firewallRise;
    public Sprite[] firewallLoop;
    public Sprite[] firewallEnd;
    [Min(1f)] public float firewallFps = 14f;            // 불길 프레임 속도
    [Min(0.1f)] public float firewallSizeMul = 1.05f;    // 불길 그림 가로 = 판정 폭 x 배율, 조각이 과하게 겹치지 않게
    [Min(0.1f)] public float firewallSpacingMul = 1f;    // 불길 그림 간격 = 판정 폭 x 배율

    [Header("조준 레이저 불덩이 (Boss1_effect_0 둘째 줄)")]
    public Sprite[] fireballFrames;
    [Min(1f)] public float fireballFps = 16f;

    [Header("발자국 (boss1_footprint_clean: 터짐 / 금 / 흙먼지)")]
    public Sprite[] footprintBurst;
    public Sprite[] footprintCrack;
    public Sprite[] footprintDust;
    [Min(1f)] public float footprintFps = 16f;

    [Header("땅 불길 (Boss1_groundFire)")]
    public Sprite[] groundFireFrames;
    [Min(1f)] public float groundFireFps = 14f;
    [Min(0f)] public float groundFireFadeOut = 0.45f; // 상승·사그라듦 프레임 뒤에 마지막 불빛을 서서히 지울 시간

    [Header("기절 (stun_effect 첫 줄)")]
    public Sprite[] stunFrames;
    [Min(1f)] public float stunFps = 8f;
    [Min(0.1f)] public float stunSizePlayer = 1.8f;      // 플레이어 머리 위 가로 크기 (월드)
    public float stunOffsetPlayer = 0.15f;               // 플레이어 머리 위 간격 (월드)
    [Min(0.1f)] public float stunSizeBoss = 3f;          // 보스 머리 위 가로 크기 (월드)
    public float stunOffsetBoss = -0.6f;                 // 보스 그림 위 끝 기준 높이 (월드, 음수면 머리 쪽으로 내림)

    [Header("숨고르기 눈 감기 (Boss_Anjanath_EyesClosed, 원본과 같은 이름)")]
    public Sprite[] eyesClosedFrames;

    // 머리 위 기절 표시 (Stop할 때까지 반복)
    public SpriteFxAnimator StunOn(Transform target, bool boss)
    {
        if (target == null || stunFrames == null || stunFrames.Length == 0) return null;
        SpriteRenderer body = target.GetComponent<SpriteRenderer>();
        float top = body != null ? body.bounds.max.y - target.position.y : 1f;
        Vector3 offset = Vector3.up * (top + (boss ? stunOffsetBoss : stunOffsetPlayer));
        SpriteFxAnimator fx = SpriteFx.Loop(stunFrames, target, offset, boss ? stunSizeBoss : stunSizePlayer, stunFps, -1f, 9, Color.white);
        if (fx != null) fx.steady = true;
        return fx;
    }
}
