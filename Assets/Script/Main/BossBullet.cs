using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossBullet : MonoBehaviour
{
    
    public float launchForce;                       // 발사할 힘의 크기
    public float damage;                            // 발사체 데미지
    public RuntimeAnimatorController[] animCon;     // 애니메이터 배열

    Rigidbody2D rb;                                 // Rigidbody 컴포넌트를 가져오기 위한 변수
    Animator anim;                                  // 발사체의 애니메이터

    // 오브젝트가 생성되면 자동으로 실행되는 메서드
    private void Awake()
    {
        // Rigidbody 컴포넌트를 가져옴
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
    }

    private void Start()
    {
        StartCoroutine(ResetBullet());
    }

    // 발사체 초기화 함수
    public void Init(float damage, Vector3 dir, int index)
    {
        this.damage = damage;
        velocity = dir;

        anim.runtimeAnimatorController = animCon[index];
        RefreshStop();
    }

    private Vector2 velocity;                       // 원래 날아가는 속도

    // 시간 정지로 느려진 배율(TimeStop.Boss)을 곱함 (쏠 때, 느려지기 시작하거나 제 속도로 돌아올 때)
    public void RefreshStop()
    {
        rb.linearVelocity = velocity * TimeStop.Boss.scale;
        anim.speed = TimeStop.Boss.scale;
    }

    // 벽이나 기타 오브젝트에 부딪힐 경우 파괴되는 코드
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            // 이미 쓰러졌으면 피격 모션을 다시 재생하지 않음
            if (GameManager.instance.health <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }

            // 회피 무적 중에는 발사체만 사라지고 데미지와 피격 모션 없음
            if (GameManager.instance.player.IsInvincible)
            {
                gameObject.SetActive(false);
                return;
            }

            // 랜스 방어 중이면 패링 (피해 무효)
            if (GameManager.instance.player.TryBlockHit(true))
            {
                gameObject.SetActive(false);
                return;
            }

            // 맞은 자리(플레이어 몸에서 탄에 가장 가까운 곳) 작은 폭발. 탄 위치에 두면 보스 발밑에서 바로 맞을 때 보스 얼굴에서 터짐
            SpriteFx.Explosion(collision.ClosestPoint(transform.position), 0.9f);

            // 발사체가 플레이어와 접촉 시 데미지 입음
            GameManager.instance.health -= damage * MainWeaponController.DamageTakenScale;
            PlayerHitFeedback.Play(PlayerHitGrade.Fatal);

            // 플레이어 데미지, 사망 애니메이션 조정
            Animator anim = collision.gameObject.GetComponent<Animator>();

            // 발사체 비활성화
            gameObject.SetActive(false);
            
            // 피격음 재생
            GameManager.instance.player.PlayHitSound();

            // 피격 모션
            anim.SetTrigger("Damage");
        } 
        else if (collision.CompareTag("Wall"))
        {
            // 발사체가 울타리와 접촉 시 비활성화
            gameObject.SetActive(false);
        }
    }

    private IEnumerator ResetBullet()
    {
        // 보스 발사체가 필드에 남아있을경우 비활성화
        yield return TimeStop.Boss.Wait(10.0f);
        gameObject.SetActive(false);
    }
}
