using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 8방향 글자 외곽선
// Unity 기본 Outline은 대각선 4방향으로만 복사해서, 두껍게 주면 글자 모서리가 뾰족뾰족(톱니)해 보인다.
// 위·아래·좌·우 + 대각선 8방향으로 한 번에 복사해 둥글고 고른 테두리를 만든다 (Outline을 여러 개 겹치는 것보다 정점도 적음).
[AddComponentMenu("UI/Effects/Soft Outline (8방향)")]
public class SoftOutline : BaseMeshEffect
{
    public Color color = Color.black;
    [Min(0f)] public float distance = 2f;
    [Range(4, 24)] public int directions = 8;                // 복사하는 방향 수 (작은 글씨는 16이 더 매끈함)
    public bool useGraphicAlpha = true;                      // 글자가 서서히 사라질 때 테두리도 함께

    private static readonly List<UIVertex> source = new List<UIVertex>();
    private static readonly List<UIVertex> result = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0 || distance <= 0f)
            return;
        source.Clear();
        vh.GetUIVertexStream(source);
        int count = source.Count;
        result.Clear();
        int copies = Mathf.Max(4, directions);
        if (result.Capacity < count * (copies + 1)) result.Capacity = count * (copies + 1);

        for (int dir = 0; dir < copies; dir++)
        {
            float turn = dir * Mathf.PI * 2f / copies;
            Vector3 offset = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn)) * distance;
            for (int i = 0; i < count; i++)
            {
                UIVertex v = source[i];
                v.position += offset;
                Color32 c = color;
                if (useGraphicAlpha) c.a = (byte)(c.a * source[i].color.a / 255);
                v.color = c;
                result.Add(v);
            }
        }
        result.AddRange(source);                             // 글자 본체는 맨 위
        vh.Clear();
        vh.AddUIVertexTriangleStream(result);
    }
}
