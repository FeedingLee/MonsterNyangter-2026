using UnityEngine;

// 보스 등장 때 필드 정리: 일반 몬스터·중간보스·경험치 구슬·코인·보상 상자를 보상 없이 스르륵 사라지게 함 (보스만 남음)
public static class BossFieldClear
{
    public static void Run()
    {
        float t = RunConfig.Instance != null ? RunConfig.Instance.bossClearFadeTime : 0.6f;

        foreach (Enemy e in Object.FindObjectsOfType<Enemy>())
        {
            if (e.GetComponent<BossPattern>() != null)       // 메인 보스는 제외
                continue;
            e.FadeVanish(t);
        }

        foreach (MiniBoss b in Object.FindObjectsOfType<MiniBoss>())
        {
            b.HideForNight(t, 0f);                           // 은신과 같은 방식으로 투명해지며 꺼짐 (가라앉지 않음, 상자 없음)
        }

        foreach (Exp x in Object.FindObjectsOfType<Exp>())
        {
            x.FadeOut(t);
        }

        Coin.FadeAll(t);

        foreach (RewardBox box in Object.FindObjectsOfType<RewardBox>())
        {
            box.FadeOut(t);
        }
    }
}
