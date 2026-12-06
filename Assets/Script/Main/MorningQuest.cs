using System.Collections.Generic;
using UnityEngine;

// 아침 선택지 의뢰(도전) 진행 판정
// 의뢰마다 목표 진행 글자, 판정 시점(낮 끝 = 귀환 준비 시작 / 밤 끝 = 아침), 성공·실패 처리를 가진다.
// 능력치 판 효과 영역에 '의뢰: 이름 (진행)' 줄로 표시하고, 다음 아침에 지운다.
public static class MorningQuest
{
    public enum State { Active, Success, Fail }
    public enum Judge { None, DayEnd, NightEnd }

    public class Quest
    {
        public string name;
        public Judge judge = Judge.None;                     // None = 목표 없는 의뢰 (표시만 '오늘')
        public State state = State.Active;
        public System.Func<string> progress;                 // 진행 중 표시 (예: '둥지 1/2')
        public System.Func<bool> check;                      // 판정 시 성공 여부
        public System.Action onSuccess;
        public System.Action onFail;
        public System.Action tick;                           // 낮 동안 매 프레임 (욕심쟁이의 가방 피격 감시)
        public System.Action onNightStart;                   // 밤 시작 (엘리트 토벌 조건 해제)
        public System.Action onCancel;                       // 보스 등장·새 판으로 판정 없이 지울 때 (세탁 중! 봉인 해제)
        public string successText = "성공";
        public string failText = "실패";

        public bool HasGoal => judge != Judge.None;
    }

    private static readonly List<Quest> quests = new List<Quest>();
    public static IReadOnlyList<Quest> Quests => quests;

    private static MorningCardValues V => RunConfig.Instance.morningCards;

    // 새 판
    public static void Reset()
    {
        CancelAll();
    }

    // 낮 동안 매 프레임 (DayNightCycle.Update)
    public static void Tick()
    {
        foreach (Quest q in new List<Quest>(quests))
            if (q.state == State.Active) q.tick?.Invoke();
    }

    // 밤 시작 (BeginNight)
    public static void OnNightStart()
    {
        foreach (Quest q in new List<Quest>(quests))
        {
            System.Action a = q.onNightStart;
            q.onNightStart = null;                           // 끝없는 밤처럼 밤이 이어져도 한 번만
            a?.Invoke();
        }
    }

    public static void Start(Quest q)
    {
        if (q != null) quests.Add(q);
    }

    // 낮 끝 (귀환 준비 시작, 귀환 준비 없이 밤이 되면 밤 시작)
    public static void OnDayEnd() => JudgeAll(Judge.DayEnd);

    // 밤 끝 (아침 전환): 밤 끝 판정 후 지난 의뢰 줄 전부 삭제
    public static void OnMorning()
    {
        JudgeAll(Judge.DayEnd);                              // 혹시 낮 끝 판정이 빠졌으면 여기서
        JudgeAll(Judge.NightEnd);
        quests.Clear();
    }

    // 보스 등장: 판정 없이 삭제 (도전 효과 즉시 해제와 같이)
    public static void CancelAll()
    {
        foreach (Quest q in new List<Quest>(quests))
        {
            System.Action a = q.onCancel;
            q.onCancel = null;
            a?.Invoke();
        }
        quests.Clear();
    }

    // 판정 시점 전에 즉시 실패 (예: 욕심쟁이의 가방 첫 피격)
    public static void FailNow(Quest q)
    {
        if (q == null || q.state != State.Active) return;
        q.state = State.Fail;
        q.onFail?.Invoke();
    }

    private static void JudgeAll(Judge when)
    {
        foreach (Quest q in new List<Quest>(quests))
        {
            if (q.state != State.Active || q.judge != when) continue;
            bool ok = q.check != null && q.check();
            q.state = ok ? State.Success : State.Fail;
            if (ok) q.onSuccess?.Invoke();
            else q.onFail?.Invoke();
            if (DayNightCycle.Instance != null)
                DayNightCycle.Instance.ShowBanner(q.name + (ok ? " 의뢰 " + q.successText + "!" : " 의뢰 " + q.failText + "..."));
        }
    }

    // 능력치 판 한 줄 (색 포함)
    public static string Line(Quest q, out Color color)
    {
        MorningCardValues v = V;
        string tail;
        if (!q.HasGoal)
        {
            tail = "오늘";
            color = v.questColor;
        }
        else if (q.state == State.Success)
        {
            tail = q.successText;
            color = v.questSuccessColor;
        }
        else if (q.state == State.Fail)
        {
            tail = q.failText;
            color = v.questFailColor;
        }
        else
        {
            tail = q.progress != null ? q.progress() : "진행";
            color = v.questColor;
        }
        return "의뢰: " + q.name + " (" + tail + ")";
    }
}
