using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Exp : MonoBehaviour
{
    public Sprite[] expSprites = new Sprite[3];         // exp 스프라이트 배열
    SpriteRenderer sprite;                              // exp 오브젝트의 스프라이트를 변경하기 위해 선언

    public void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
    }

    private float fadeTime = -1f;                       // 스르륵 사라지는 중이면 남은 시간 계산용 (보스 등장 정리)
    private float fadeDuration;
    private Color fadeColor;

    // 보상 없이 투명해지며 꺼짐 (줍지 못함)
    public void FadeOut(float duration)
    {
        if (!gameObject.activeInHierarchy || fadeTime >= 0f)
            return;
        fadeTime = 0f;
        fadeDuration = Mathf.Max(0.01f, duration);
        fadeColor = sprite.color;
        Collider2D c = GetComponent<Collider2D>();
        if (c != null) c.enabled = false;
    }

    public void Update()
    {
        if (fadeTime >= 0f)
        {
            fadeTime += Time.deltaTime;
            float k = Mathf.Clamp01(fadeTime / fadeDuration);
            sprite.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, fadeColor.a * (1f - k));
            if (k >= 1f) gameObject.SetActive(false);
            return;
        }
        if (Item.Exp_Bonus == 1)
        {
            sprite.color = new Color(255f / 255f, 30f / 255f, 0f / 255f, 255f / 255f);                   
        }
        else if (Item.Exp_Bonus == 0)
        {
            sprite.color = Color.white;   // 색은 0~1 (255로 두면 유니티 6에서 하얀 덩어리로 보임)
        }
    }

    public void OnEnable()
    {
        fadeTime = -1f;                                 // 풀에서 다시 꺼내면 사라지기 상태 초기화
        Collider2D c = GetComponent<Collider2D>();
        if (c != null) c.enabled = true;
        // exp가 활성화 될 때마다 스프라이트 변경
        int x = Random.Range(0, expSprites.Length - 1);
        sprite.sprite = expSprites[x];
    }

    public void OnTriggerEnter2D(Collider2D collision)
    {
        // 충돌한 오브젝트의 이름이 Player 인 경우
        if (collision.gameObject.name == "Player")
        {
            AudioManager.instance.PlayPickup();                 // 이어서 주울수록 높아짐
            SpriteFx.PickupSpark(transform.position);
            // Player 의 경험치 증가
            GameManager.instance.GetExp();
            if (Item.Exp_Bonus == 1)
            {
                GameManager.instance.GetExp();
            }
            // 오브젝트 비활성화
            gameObject.SetActive(false);
        }
    }
}
