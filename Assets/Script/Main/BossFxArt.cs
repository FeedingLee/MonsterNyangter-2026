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
    [Min(0.1f)] public float firewallThickness = 1.7f;   // 불길 그림 크기 추가 배율 (두껍고 높게. 간격은 그대로라 서로 겹쳐 빽빽해짐, 판정 폭은 그대로)
    [Min(0f)] public float firewallGlowWidth = 1.6f;     // 바닥 불빛 띠 폭 = 판정 폭 x 배율 (가장자리는 흐려짐, 0이면 없음)
    public Color firewallGlowColor = new Color(1f, 0.42f, 0.08f, 0.5f);   // 바닥 불빛 띠 색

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
    [Range(0f, 1f)] public float stunBossHeadDrop = 0.3f; // 보스: 그림 위 끝에서 그림 높이의 이 비율만큼 내려온 곳 (정면 그림이라 머리가 그림 가운데쯤에 있음)
    [Min(0)] public int stunLoopFrom = 2;                // 이 프레임부터 반복 (연결된 4장 중 앞 2장은 별이 2개뿐인 등장 장면이라 한 번만 재생)
    [Range(-0.5f, 0.5f)] public float stunArtShiftX = 0.08f; // 별 그림이 칸 가운데보다 왼쪽에 그려진 만큼 오른쪽으로 옮김 (가로 크기 대비)

    [Header("숨고르기 눈 감기 (Boss_Anjanath_EyesClosed, 원본과 같은 이름)")]
    public Sprite[] eyesClosedFrames;

    // 머리 위 기절 표시 (Stop할 때까지 반복)
    public SpriteFxAnimator StunOn(Transform target, bool boss)
    {
        if (target == null || stunFrames == null || stunFrames.Length == 0) return null;
        SpriteRenderer body = target.GetComponent<SpriteRenderer>();
        float top = body != null ? body.bounds.max.y - target.position.y : 1f;
        float size = boss ? stunSizeBoss : stunSizePlayer;
        float height = boss && body != null ? top - body.bounds.size.y * stunBossHeadDrop : top + stunOffsetPlayer;
        Vector3 offset = new Vector3(size * stunArtShiftX, height, 0f);
        SpriteFxAnimator fx = SpriteFx.Loop(stunFrames, target, offset, size, stunFps, -1f, 9, Color.white);
        if (fx != null)
        {
            fx.steady = true;
            fx.loopFrom = Mathf.Min(stunLoopFrom, stunFrames.Length - 1);   // 별이 다 나온 뒤 장면만 반복 (처음으로 돌아가며 끊겨 보이지 않게)
        }
        return fx;
    }
}
