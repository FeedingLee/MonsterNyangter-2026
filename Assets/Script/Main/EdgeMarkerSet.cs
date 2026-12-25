using System.Collections.Generic;
using UnityEngine;

// 대상마다 정해진 방향 표시. 순번으로 나눠 쓰면 대상 순서가 바뀔 때마다 표시가 다른 대상 쪽으로 화면을 가로질러 뛰므로, 한 대상은 사라질 때까지 같은 표시를 씀
public class EdgeMarkerSet<T> where T : Object
{
    private readonly Dictionary<T, EdgeMarker> used = new Dictionary<T, EdgeMarker>();
    private readonly Stack<EdgeMarker> spare = new Stack<EdgeMarker>();
    private readonly List<T> gone = new List<T>();

    public bool Has(T target) { return used.ContainsKey(target); }

    // 이번 프레임에 표시할 대상만 남기고 나머지 표시는 끔
    public void Keep(List<T> targets)
    {
        gone.Clear();
        foreach (T t in used.Keys) if (!targets.Contains(t)) gone.Add(t);
        foreach (T t in gone)
        {
            EdgeMarker m = used[t];
            used.Remove(t);
            if (m == null) continue;
            m.Show(false);
            spare.Push(m);
        }
    }

    public EdgeMarker For(T target, System.Func<EdgeMarker> create)
    {
        if (!used.TryGetValue(target, out EdgeMarker m) || m == null)
        {
            m = null;
            while (m == null && spare.Count > 0) m = spare.Pop();
            if (m == null) m = create();
            used[target] = m;
        }
        m.Show(true);
        return m;
    }
}
