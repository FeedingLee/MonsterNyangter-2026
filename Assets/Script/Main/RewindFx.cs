using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 되감기 연출: 캐릭터를 중심으로 거꾸로 도는 시계 + 되짚어 갈 길의 고양이 발자국 + 도착할 때 옅은 빛
// - 시계와 빛은 화면 위 UI로 그려 세상이 회색이 되어도 푸른색이 남고, 기존 UI보다는 뒤에 그림
// - 진행은 RewindCard가 매 프레임 Show로 알려 줌 (레벨업·일시정지 중에는 부르지 않아 같이 멈춤)
[DefaultExecutionOrder(9000)]                                // 카메라가 캐릭터를 따라간 뒤에 자리를 맞춤
public class RewindFx : MonoBehaviour
{
    private const float ClockRadius = 50f;                   // 시계판 그림에서 고리 반지름 (픽셀)
    private const float PawPopTime = 0.16f;                  // 발자국이 나타나고 사라지는 시간

    private class Paw
    {
        public Image image;
        public Vector2 position;                             // 월드
        public float at;                                     // 길에서의 위치 0~1
        public float shown, gone;                            // 나타난 정도, 사라진 정도
    }

    private Transform target;
    private readonly List<Vector2> path = new List<Vector2>();
    private RectTransform clock;
    private RectTransform minuteHand, hourHand;
    private readonly List<(Image image, float alpha)> parts = new List<(Image, float)>();
    private Image flash;
    private readonly List<Paw> paws = new List<Paw>();
    private float canvasScale = 1f;
    private bool finishing;
    private float outTime;

    public static RewindFx Begin(Transform player, List<Vector2> path)
    {
        GameObject go = new GameObject("Rewind Fx", typeof(RectTransform));
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;                            // 체력·미니맵 등 기존 화면 UI 뒤
        RewindFx fx = go.AddComponent<RewindFx>();
        fx.target = player;
        fx.path.AddRange(path);
        fx.Build();
        fx.Apply(0f, 0f);
        return fx;
    }

    private void Build()
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        flash = NewImage("Flash", transform, null, 0f);
        flash.color = Color.clear;                           // 도착할 때만 켜짐
        flash.rectTransform.anchorMin = Vector2.zero;
        flash.rectTransform.anchorMax = Vector2.one;
        flash.rectTransform.offsetMin = flash.rectTransform.offsetMax = Vector2.zero;

        BuildPaws(c);

        clock = new GameObject("Clock", typeof(RectTransform)).GetComponent<RectTransform>();
        clock.SetParent(transform, false);
        clock.anchorMin = clock.anchorMax = Vector2.zero;
        NewImage("Face", clock, c.rewindClock, 1f).SetNativeSize();   // 그림 1픽셀 = 1, 전체 배율로 맞춤
        hourHand = Hand("Hour", c.rewindHourHand);
        minuteHand = Hand("Minute", c.rewindMinuteHand);
    }

    private RectTransform Hand(string name, Sprite sprite)
    {
        Image image = NewImage(name, clock, sprite, 1f);
        image.SetNativeSize();
        RectTransform hand = image.rectTransform;
        hand.pivot = new Vector2(0.5f, 12f / 64f);           // 바늘 축
        hand.anchoredPosition = Vector2.zero;
        return hand;
    }

    // 길을 따라 왼발·오른발을 번갈아 놓음. 방향은 걸어온 방향(되짚어 가는 방향의 반대)
    private void BuildPaws(GimmickCatalog c)
    {
        float next = c.rewindPawSpacing, walked = 0f;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Vector2 a = path[i], step = path[i + 1] - a;
            float length = step.magnitude;
            if (length < 0.0001f) continue;
            Vector2 dir = step / length, side = new Vector2(-dir.y, dir.x);
            while (next <= walked + length)
            {
                float t = (next - walked) / length;
                Paw p = new Paw
                {
                    image = NewImage("Paw", transform, c.rewindPaw, 1f),
                    position = a + step * t + side * (paws.Count % 2 == 0 ? c.rewindPawSide : -c.rewindPawSide) + Vector2.down * 0.3f,   // 발밑
                    at = (i + t) / (path.Count - 1),
                };
                p.image.rectTransform.anchorMin = p.image.rectTransform.anchorMax = Vector2.zero;
                p.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - 90f);
                p.image.color = Color.clear;
                paws.Add(p);
                next += c.rewindPawSpacing;
            }
            walked += length;
        }
    }

    // on: 멈칫하는 동안 캐릭터 가까운 발자국부터 차례로 찍힘, k: 되짚어 지나간 발자국은 커지며 사라짐
    private void UpdatePaws(float on, float k)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float size = 16f * Mathf.Max(1f, Mathf.Round(GimmickCatalog.Instance.rewindPawSize * WorldToCanvas(cam) / 16f));   // 16픽셀 그림의 정수 배
        foreach (Paw p in paws)
        {
            if (on >= p.at) p.shown = Mathf.Min(1f, p.shown + Time.deltaTime / PawPopTime);
            if (k > 0f && k >= p.at || finishing) p.gone = Mathf.Min(1f, p.gone + Time.deltaTime / PawPopTime);
            RectTransform r = p.image.rectTransform;
            r.anchoredPosition = (Vector2)cam.WorldToScreenPoint(p.position) / canvasScale;
            r.sizeDelta = Vector2.one * size;
            r.localScale = Vector3.one * (Mathf.Lerp(1.7f, 1f, p.shown) + p.gone * 0.6f);
            p.image.color = new Color(1f, 1f, 1f, p.shown * (1f - p.gone));
        }
    }

    // 월드 1이 캔버스에서 차지하는 길이
    private float WorldToCanvas(Camera cam)
    {
        canvasScale = Mathf.Max(0.0001f, transform.localScale.x);
        Vector3 at = target != null ? target.position : Vector3.zero;
        return (cam.WorldToScreenPoint(at + Vector3.right).x - cam.WorldToScreenPoint(at).x) / canvasScale;
    }

    private Image NewImage(string name, Transform parent, Sprite sprite, float alpha)
    {
        Image image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.raycastTarget = false;
        if (parent == clock) parts.Add((image, alpha));
        return image;
    }

    // on: 나타나는 정도 0~1 (멈칫하는 동안), k: 되짚어 간 정도 0~1
    public void Show(float on, float k)
    {
        showOn = on;
        showK = k;
    }

    private float showOn, showK;

    private void Apply(float on, float k)
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        float ease = 1f - (1f - on) * (1f - on);
        PlaceClock(Mathf.Lerp(1.6f, 1f, ease), ease);
        SetHands(k);

        UpdatePaws(on, k);
    }

    private void SetHands(float k)
    {
        float turned = GimmickCatalog.Instance.rewindClockTurns * 360f * k;   // 양수 = 시계 반대 방향
        minuteHand.localRotation = Quaternion.Euler(0f, 0f, turned);
        hourHand.localRotation = Quaternion.Euler(0f, 0f, -60f + turned / 6f);
    }

    private void PlaceClock(float scale, float alpha)
    {
        Camera cam = Camera.main;
        if (cam == null || target == null) return;
        GimmickCatalog c = GimmickCatalog.Instance;
        float pixel = c.rewindClockSize * WorldToCanvas(cam) / (ClockRadius * 2f) * scale;   // 그림 1픽셀의 화면 크기
        Vector2 at = (Vector2)cam.WorldToScreenPoint(target.position) / canvasScale;
        if (Mathf.Approximately(scale, 1f))                  // 다 나타난 뒤에는 도트 크기가 고르게 보이도록 정수로 맞춤
        {
            pixel = Mathf.Max(1f, Mathf.Round(pixel));
            at = new Vector2(Mathf.Round(at.x), Mathf.Round(at.y));
        }
        clock.anchoredPosition = at;
        clock.localScale = Vector3.one * pixel;
        foreach ((Image image, float a) in parts) image.color = new Color(1f, 1f, 1f, c.rewindClockColor.a * a * alpha);
    }

    // 끝: 시계가 크게 퍼지며 사라지고 화면이 옅게 밝아졌다가 돌아옴
    public void Finish()
    {
        finishing = true;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (!finishing)
        {
            Apply(showOn, showK);
            return;
        }
        GimmickCatalog c = GimmickCatalog.Instance;
        outTime += Time.deltaTime;
        float k = Mathf.Clamp01(outTime / c.rewindClockOutTime);
        PlaceClock(Mathf.Lerp(1f, 1.8f, 1f - (1f - k) * (1f - k)), 1f - k);
        Color light = c.rewindClockColor;
        light.a = c.rewindFlash * (1f - k) * (1f - k);
        flash.color = light;
        UpdatePaws(1f, 1f);
        if (k >= 1f || target == null) Destroy(gameObject);
    }
}
