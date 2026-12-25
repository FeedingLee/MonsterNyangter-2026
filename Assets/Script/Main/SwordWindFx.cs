using UnityEngine;

// 쌍검 검풍: 날아가는 동안 옅은 잔상을 남기고, 사거리 끝에서 투명해지며 사라짐
public class SwordWindFx : MonoBehaviour
{
    public float life = 0.4f;
    [Min(0.01f)] public float ghostInterval = 0.05f;         // 잔상 간격
    [Range(0f, 1f)] public float ghostAlpha = 0.3f;          // 잔상 진하기
    [Range(0.05f, 1f)] public float fadeRate = 0.3f;         // 마지막 이 비율 동안 옅어짐

    private SpriteRenderer body;
    private float time;
    private float nextGhost;

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        nextGhost = ghostInterval;
    }

    private void Update()
    {
        time += TimeStop.World.deltaTime;                      // 시간 정지로 멈춰 있는 동안에는 사거리·잔상도 멈춤
        if (time >= life)
        {
            Destroy(gameObject);
            return;
        }
        float left = (life - time) / Mathf.Max(0.01f, life * fadeRate);
        body.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left));

        if (time >= nextGhost)
        {
            nextGhost += ghostInterval;
            GameObject go = new GameObject("Sword Wind Ghost");
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = body.sprite;
            r.flipY = body.flipY;
            r.sharedMaterial = body.sharedMaterial;
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder - 1;
            r.color = new Color(1f, 1f, 1f, ghostAlpha * body.color.a);
            go.AddComponent<FadeAndDestroy>().life = 0.12f;
        }
    }
}
