using UnityEngine;

// 레벨업 피드백: 카드 창(연속 레벨업·완성/시너지 팝업·아침 선택지까지)이 모두 닫힌 직후 1회
// 빛 고리 + 약한 화면 흔들림 + 둘레의 낮 일반 몬스터 밀어내기. 수치는 RunConfig '행동 피드백'
public class ActionFeedback : MonoBehaviour
{
    private static ActionFeedback instance;
    private bool levelPending;
    private int clearFrames;                                 // 창이 모두 닫힌 뒤 지난 프레임 (이어서 열리는 창을 기다림)
    private int pushStopId = -1;                             // 이 정지가 풀릴 때 밀어내기로 예약함

    public static int LevelBursts { get; private set; }      // 확인용: 이번 판 레벨업 연출 수
    public static int LevelPushes { get; private set; }      // 확인용: 밀어내기를 실행한 수
    public static int LastPushed { get; private set; }       // 확인용: 마지막에 민 몬스터 수

    private void Awake()
    {
        instance = this;
        LevelBursts = LevelPushes = LastPushed = 0;
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    // 레벨이 오를 때마다 부름 (시작 전 보너스 선택은 제외)
    public static void OnLevelUp()
    {
        if (instance == null) return;
        instance.levelPending = true;
        instance.clearFrames = 0;
    }

    private void Update()
    {
        if (!levelPending) return;
        GameManager gm = GameManager.instance;
        bool busy = gm == null || !gm.isLive || Time.timeScale <= 0f || !LevelUp.instance.LevelUpFinish || SynergyPopup.IsOpen
            || MorningChoice.IsOpen || UpgradeShop.IsOpen || DayNightCycle.PendingLevels > 0;
        clearFrames = busy ? 0 : clearFrames + 1;
        if (clearFrames < 2) return;
        levelPending = false;
        LevelBursts++;

        RunConfig c = RunConfig.Instance;
        SpriteFx.LevelUpRing(gm.player.transform.position, c.levelPushRadius, c.levelRingColor);
        HitFeedback.Shake(WeaponSynergy.Data.shakeWeakPower);

        // 시간 정지로 멈춘 몬스터는 자리가 고정돼 있어, 풀릴 때 밀어냄 (한 정지에 1회)
        if (!TimeStop.Active) Push();
        else if (pushStopId != TimeStop.StopId)
        {
            pushStopId = TimeStop.StopId;
            TimeStop.OnRelease(Push);
        }
    }

    private static void Push()
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.player == null) return;
        RunConfig c = RunConfig.Instance;
        Vector2 from = gm.player.transform.position;
        LevelPushes++;
        LastPushed = 0;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(from, c.levelPushRadius))
            if (hit.TryGetComponent(out Enemy e) && e.PushAway(from, c.levelPushDistance, c.levelPushTime)) LastPushed++;
    }
}
