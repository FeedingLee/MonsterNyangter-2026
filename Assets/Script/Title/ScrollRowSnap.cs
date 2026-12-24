using UnityEngine;
using UnityEngine.UI;

// 스크롤 목록을 줄 단위로 멈춤: 휠·막대를 놓으면 움직인 방향의 다음 줄까지 이어서 맞춤 (줄이 반쯤 잘려 보이지 않게)
public class ScrollRowSnap : MonoBehaviour
{
    [Min(1f)] public float pitch = 100f;                     // 줄 간격 (UI 단위)
    [Min(0f)] public float waitTime = 0.06f;                 // 움직임이 멈춘 뒤 맞추기까지
    [Min(1f)] public float snapSpeed = 1400f;                // 맞추는 속도 (UI 단위/초)

    private ScrollRect scroll;
    private float restY, lastY, movedAt;

    public void Init(ScrollRect target, float rowPitch)
    {
        scroll = target;
        pitch = Mathf.Max(1f, rowPitch);
    }

    private void OnEnable() => movedAt = 0f;

    private void LateUpdate()
    {
        if (scroll == null || scroll.content == null) return;
        RectTransform c = scroll.content;
        float y = c.anchoredPosition.y;
        if (Mathf.Abs(y - lastY) > 0.5f) movedAt = Time.unscaledTime;
        lastY = y;
        if (Input.GetMouseButton(0) || Time.unscaledTime - movedAt < waitTime) return;

        float max = Mathf.Max(0f, c.rect.height - scroll.viewport.rect.height);
        float row = y / pitch;
        float goal = y > restY + 1f ? Mathf.Ceil(row - 0.02f) : y < restY - 1f ? Mathf.Floor(row + 0.02f) : Mathf.Round(row);
        goal = Mathf.Clamp(goal * pitch, 0f, max);
        y = Mathf.MoveTowards(y, goal, snapSpeed * Time.unscaledDeltaTime);
        c.anchoredPosition = new Vector2(c.anchoredPosition.x, y);
        lastY = y;                                           // 스스로 움직인 것은 사용자 조작으로 세지 않음
        if (Mathf.Approximately(y, goal)) restY = goal;
    }
}
