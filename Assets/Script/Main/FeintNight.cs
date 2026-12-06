using System.Collections.Generic;
using UnityEngine;

// 지옥 '양동 작전': 고른 뒤 매일 밤, 카메라 화면 바로 바깥에서 그날 낮 몬스터가 나와 플레이어를 쫓는다.
// 낮 몬스터 풀(pool 0)을 그대로 쓰고 Enemy.FeintChaser로 표시한다. 코인 없음, 경험치 구슬 1개.
// 은신 보관·재배치·포탑 표적에서 제외, 아침 전환(NightDefense.ClearNight) 때 보상 없이 소멸.
// NightDefense.Update가 밤 동안 Tick을 부른다. 수치는 RunConfig.morningCards (feint*)
public static class FeintNight
{
    private static readonly List<Enemy> alive = new List<Enemy>();
    private static float timer;

    public static bool Active => MorningChoice.UsedHell("feint");

    // 확인용 기록 (이번 판)
    public static int SpawnedTotal { get; private set; }
    public static int MaxAliveSeen { get; private set; }
    public static int OnScreenSpawns { get; private set; }   // 화면 안에서 나온 수 (0이어야 정상)

    public static int AliveCount
    {
        get
        {
            alive.RemoveAll(e => e == null || !e.IsAlive || !e.FeintChaser || !e.gameObject.activeInHierarchy);
            return alive.Count;
        }
    }

    public static void ResetStats()
    {
        SpawnedTotal = 0;
        MaxAliveSeen = 0;
        OnScreenSpawns = 0;
    }

    // 밤 시작
    public static void BeginNight()
    {
        timer = 0f;
    }

    // 밤 동안 매 프레임 (게임 진행 중일 때만)
    public static void Tick(float deltaTime)
    {
        if (!Active)
            return;

        MorningCardValues v = RunConfig.Instance.morningCards;
        timer += deltaTime;
        if (timer < v.feintSpawnInterval)
            return;
        if (AliveCount >= v.feintMaxAlive)
        {
            timer = v.feintSpawnInterval;                    // 자리가 나면 바로 다음 1마리
            return;
        }
        if (TrySpawn(v))
            timer -= v.feintSpawnInterval;
        else
            timer = v.feintSpawnInterval;                    // 자리를 못 찾으면 다음 프레임에 다시
    }

    // 밤 시야 반경 (월드 단위): 화면 높이 x nightVisionRadius x 밤 시야 배율
    public static float VisionRadius
    {
        get
        {
            Camera cam = Camera.main;
            float screenH = cam != null && cam.orthographic ? 2f * cam.orthographicSize : 10f;
            return screenH * RunConfig.Instance.nightVisionRadius * RunStats.Get(RunStat.NightVision);
        }
    }

    private static bool TrySpawn(MorningCardValues v)
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.player == null)
            return false;
        Spawner spawner = gm.player.GetComponentInChildren<Spawner>(true);
        if (spawner == null)
            return false;

        Vector2 center = gm.player.transform.position;
        bool hasMap = OffscreenSpawn.TryGetMapRect(out Rect map);
        for (int i = 0; i < 12; i++)
        {
            Vector2 pos = OffscreenSpawn.Edge(center, Random.Range(0f, 360f), v.feintSpawnMargin);   // 카메라 테두리 바로 바깥
            if (hasMap && !map.Contains(pos))
                continue;                                    // 맵 밖이면 다른 방향

            // 추격 몬스터도 밤 몬스터: 밤 몬스터 체력 증가(피의 계약·둥지 습격 실패), 밤 이동속도(질주하는 밤)를 같이 받음
            float hpMul = v.feintHpMul * (1f + RunStats.Get(RunStat.NightHpAdd));
            float speedMul = v.feintSpeedMul / Mathf.Max(0.01f, RunStats.Get(RunStat.NightTravelTime));
            Enemy e = spawner.SpawnFeintChaserAt(pos, hpMul, speedMul);
            if (e == null)
                return false;
            alive.Add(e);
            SpawnedTotal++;
            MaxAliveSeen = Mathf.Max(MaxAliveSeen, AliveCount);
            if (OnScreen(pos)) OnScreenSpawns++;
            return true;
        }
        return false;
    }

    private static bool OnScreen(Vector2 pos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 vp = cam.WorldToViewportPoint(pos);
        return vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
    }

    // 아침 전환·새 판: 보상 없이 소멸
    public static void ClearAll()
    {
        foreach (Enemy e in new List<Enemy>(alive))
        {
            if (e != null && e.IsAlive && e.FeintChaser) e.Vanish();
        }
        alive.Clear();
    }
}
