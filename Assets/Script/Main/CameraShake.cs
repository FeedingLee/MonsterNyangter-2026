using System.Collections;
using UnityEngine;

// 화면 흔들림 (어디서든 CameraShake.Play(세기, 시간))
// 메인 카메라는 Cinemachine이 매 프레임 위치를 정하므로, 그 다음(LateUpdate 마지막)에 흔들림만큼 옮겨 그리고
// 화면을 그린 뒤 원래 위치로 되돌린다. 게임 정지(timeScale 0) 중에는 흔들지 않는다.
// 게이지 방식: 실제 흔들림 = 게이지 제곱 x shakeMaxOffset. 겹치면 세기가 더해지되 shakeMaxOffset을 넘지 않는다.
[DefaultExecutionOrder(10000)]
public class CameraShake : MonoBehaviour
{
    private static CameraShake instance;

    private float gauge;                                     // 0~1
    private Vector3 applied;
    private readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
    private bool restoring;

    // 확인용: 이번 프레임에 화면이 옮겨진 거리, 지금 게이지
    public static float CurrentOffset => instance != null ? instance.applied.magnitude : 0f;
    public static float Gauge => instance != null ? instance.gauge : 0f;

    // 세기(월드 단위). 시간은 게이지 감소 속도(shakeDecay)로 정해져 쓰지 않음 (0 이하면 흔들지 않는 것만 유지)
    public static void Play(float power, float time)
    {
        Camera cam = Camera.main;
        if (cam == null || power <= 0f || time <= 0f)
            return;

        if (instance == null || instance.gameObject != cam.gameObject)
        {
            instance = cam.GetComponent<CameraShake>();
            if (instance == null)
            {
                instance = cam.gameObject.AddComponent<CameraShake>();
            }
        }

        float max = Mathf.Max(0.001f, WeaponSynergy.Data.shakeMaxOffset);
        instance.gauge = Mathf.Min(1f, Mathf.Sqrt(instance.gauge * instance.gauge + power / max));
    }

    // 약: 무기 전용 스킬, 필살기 / 강: 각성 효과 (세기·시간은 시너지 데이터 인스펙터에서 조정)
    public static void Weak()
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        Play(d.shakeWeakPower, d.shakeWeakTime);
    }

    public static void Strong()
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        Play(d.shakeStrongPower, d.shakeStrongTime);
    }

    private void LateUpdate()
    {
        if (gauge <= 0f)
            return;
        if (Time.timeScale <= 0f)
        {
            GameManager gm = GameManager.instance;
            if (gm != null && !gm.isLive) gauge = 0f;        // 창이 열려 멈춤: 다시 시작할 때 남은 흔들림이 나오지 않게
            return;
        }
        if (HitFeedback.IsStopping)                          // 히트스톱 중에는 흔들지 않고 게이지도 유지 (끝난 뒤 시작)
            return;

        WeaponSynergyData d = WeaponSynergy.Data;
        applied = (Vector3)(Random.insideUnitCircle * (gauge * gauge * d.shakeMaxOffset * MenuCatalog.SavedShakeScale));   // 설정 「화면 흔들림」
        gauge = Mathf.Max(0f, gauge - d.shakeDecay * Time.deltaTime);
        transform.position += applied;

        if (!restoring)
        {
            StartCoroutine(Restore());
        }
    }

    // 화면을 그린 뒤 원래 위치로 되돌림
    private IEnumerator Restore()
    {
        restoring = true;
        yield return endOfFrame;
        transform.position -= applied;
        applied = Vector3.zero;
        restoring = false;
    }

    private void OnDisable()
    {
        if (applied != Vector3.zero)
        {
            transform.position -= applied;
            applied = Vector3.zero;
        }
        restoring = false;
        gauge = 0f;
    }
}
