using UnityEngine;

/// <summary>
/// 바닥/천장 큰 가시 = "가느다란 기둥 + 꼭대기 가시머리" 조립 및 히트박스 생성.
///
/// ObstacleSpawner 는 큰 가시를 만들 때 루트 localScale = (h*0.75, h, 1) 로 크기를 지정합니다.
/// 이 스크립트는 Start 에서 그 scale.y 를 "전체 높이(h)"로 읽은 뒤 루트 스케일을 1로 되돌리고,
/// 머리/기둥/받침을 월드 단위로 배치합니다. → 키가 커져도 기둥만 길어지고 머리·두께는 그대로 유지.
///
/// 히트박스:
///  - KillZone (사망 판정): 실제 모양(받침 + 기둥 + 삼각 머리)에 맞춘 다각형, 살짝 안쪽으로 여유
///  - 루트 (Near Miss 판정): 같은 모양을 바깥으로 nearMissMargin 만큼 넓힌 다각형
/// </summary>
[DisallowMultipleComponent]
public class BigSpikeLayout : MonoBehaviour
{
    [Header("Parts")]
    public SpriteRenderer head;
    public SpriteRenderer pole;
    public SpriteRenderer baseplate;
    [Tooltip("사망 판정 콜라이더 (KillZone 자식)")]
    public PolygonCollider2D killCollider;
    [Tooltip("Near Miss 판정 콜라이더 (루트)")]
    public PolygonCollider2D nearMissCollider;

    [Header("Size (world units)")]
    [Tooltip("가시 머리 최대 높이")]
    public float headHeight = 1.05f;
    [Tooltip("가시 머리 폭 / 높이 비율")]
    public float headWidthRatio = 0.8f;
    [Tooltip("짧은 가시일 때 머리가 전체 높이에서 차지할 수 있는 최대 비율")]
    [Range(0.2f, 0.9f)] public float maxHeadFraction = 0.55f;
    [Tooltip("기둥 두께")]
    public float poleWidth = 0.24f;
    [Tooltip("받침 높이 (최대)")]
    public float baseHeight = 0.2f;
    [Tooltip("받침 폭 / 높이 비율")]
    public float baseWidthRatio = 3.3f;

    [Header("Wall")]
    [Tooltip("벽(바닥/천장) 속으로 묻히는 길이 (world units). 받침이 바닥 레이어에 가려져 보이지 않게 함. 위아래로 움직이는 가시도 밑동이 드러나지 않도록 넉넉하게")]
    public float wallEmbed = 1.1f;

    [Header("Hitbox")]
    [Tooltip("사망 판정을 그림보다 얼마나 안쪽으로 줄일지 (억울한 죽음 방지, 0~1 비율)")]
    [Range(0.6f, 1f)] public float killShrink = 0.88f;
    [Tooltip("Near Miss 판정 바깥 여유 (world units)")]
    public float nearMissMargin = 0.22f;

    /// <summary>현재 적용된 전체 높이</summary>
    public float Height { get; private set; } = 1f;

    void Start()
    {
        // 스포너가 지정한 높이 읽기 (회전 180도 = 천장 가시도 scale.y 는 양수)
        float h = Mathf.Abs(transform.localScale.y);
        if (h < 0.01f) h = 1f;
        transform.localScale = Vector3.one;

        Layout(h);
        SyncTint();
    }

    /// <summary>전체 높이 h 기준으로 파트 배치 + 콜라이더 생성 (로컬 원점 = 가시 중앙, 아래가 벽 쪽)</summary>
    public void Layout(float h)
    {
        Height = h;
        float y0 = -h * 0.5f - wallEmbed; // 벽 쪽 끝 (벽 속으로 wallEmbed 만큼 묻힘)
        float yTop = h * 0.5f;         // 뾰족한 끝

        float hh = Mathf.Min(headHeight, h * maxHeadFraction);
        float hw = hh * headWidthRatio;
        float bh = Mathf.Min(baseHeight, h * 0.12f);
        float bw = bh * baseWidthRatio;
        float pw = Mathf.Min(poleWidth, hw * 0.4f);
        float headBaseY = yTop - hh;

        // 받침
        Place(baseplate, new Vector2(0f, y0 + bh * 0.5f), new Vector2(bw, bh));
        // 기둥: 받침 안쪽부터 머리 안쪽까지 살짝 겹치게 (틈 방지)
        float poleBottom = y0 + bh * 0.5f;
        float poleTop = headBaseY + hh * 0.12f;
        Place(pole, new Vector2(0f, (poleBottom + poleTop) * 0.5f), new Vector2(pw, Mathf.Max(0.01f, poleTop - poleBottom)));
        // 머리
        Place(head, new Vector2(0f, headBaseY + hh * 0.5f), new Vector2(hw, hh));

        // 그리는 순서: 기둥 < 받침/머리
        if (pole != null) pole.sortingOrder = 0;
        if (baseplate != null) baseplate.sortingOrder = 1;
        if (head != null) head.sortingOrder = 1;

        BuildKillCollider(y0, yTop, headBaseY, hw, pw, bw, bh);
        BuildNearMissCollider(y0, yTop, headBaseY, hw, pw, bw, bh);
    }

    private void BuildKillCollider(float y0, float yTop, float headBaseY, float hw, float pw, float bw, float bh)
    {
        if (killCollider == null) return;
        float k = killShrink;
        float bwTop = bw * 0.54f; // 받침 윗면 폭 (스프라이트 사다리꼴 비율)
        float tipY = yTop - (yTop - headBaseY) * (1f - k) * 0.8f; // 끝은 살짝 아래로
        float headY = headBaseY + (yTop - headBaseY) * 0.06f;      // 머리 아래 모서리 살짝 위로

        killCollider.pathCount = 1;
        killCollider.SetPath(0, new[]
        {
            new Vector2(-bw * 0.5f * k, y0),
            new Vector2( bw * 0.5f * k, y0),
            new Vector2( bwTop * 0.5f * k, y0 + bh),
            new Vector2( pw * 0.5f * k, y0 + bh),
            new Vector2( pw * 0.5f * k, headY),
            new Vector2( hw * 0.5f * k, headY),
            new Vector2( 0f, tipY),
            new Vector2(-hw * 0.5f * k, headY),
            new Vector2(-pw * 0.5f * k, headY),
            new Vector2(-pw * 0.5f * k, y0 + bh),
            new Vector2(-bwTop * 0.5f * k, y0 + bh),
        });
    }

    private void BuildNearMissCollider(float y0, float yTop, float headBaseY, float hw, float pw, float bw, float bh)
    {
        if (nearMissCollider == null) return;
        float m = nearMissMargin;
        float side = Mathf.Max(pw * 0.5f + m, bw * 0.5f * 0.54f + m);
        float baseTopY = y0 + bh + m;
        float shoulderY = Mathf.Max(headBaseY - m * 0.5f, baseTopY); // 짧은 가시: 받침과 머리가 겹치는 경우

        var pts = new System.Collections.Generic.List<Vector2>(9);
        AddPoint(pts, new Vector2(-(bw * 0.5f + m), y0));
        AddPoint(pts, new Vector2(  bw * 0.5f + m,  y0));
        AddPoint(pts, new Vector2(  side, baseTopY));
        AddPoint(pts, new Vector2(  side, shoulderY));
        AddPoint(pts, new Vector2(  hw * 0.5f + m, shoulderY));
        AddPoint(pts, new Vector2(  0f, yTop + m * 0.25f)); // 끝 위쪽은 얇게 (복도 통과 시 과발동 방지)
        AddPoint(pts, new Vector2(-(hw * 0.5f + m), shoulderY));
        AddPoint(pts, new Vector2(-side, shoulderY));
        AddPoint(pts, new Vector2(-side, baseTopY));

        nearMissCollider.pathCount = 1;
        nearMissCollider.SetPath(0, pts);
    }

    /// <summary>바로 앞 점과 겹치는 점은 건너뜀 (길이 0 변 방지)</summary>
    private static void AddPoint(System.Collections.Generic.List<Vector2> pts, Vector2 p)
    {
        if (pts.Count > 0 && (pts[pts.Count - 1] - p).sqrMagnitude < 1e-6f) return;
        pts.Add(p);
    }

    /// <summary>스포너가 첫 SpriteRenderer 에 넣은 구간 색을 모든 파트에 똑같이 적용</summary>
    private void SyncTint()
    {
        var first = GetComponentInChildren<SpriteRenderer>();
        if (first == null) return;
        Color c = first.color;
        if (head != null) head.color = c;
        if (pole != null) pole.color = c;
        if (baseplate != null) baseplate.color = c;
    }

    /// <summary>스프라이트를 정확히 size(월드 단위) 크기로 맞춰 배치</summary>
    private static void Place(SpriteRenderer sr, Vector2 center, Vector2 size)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 spriteSize = sr.sprite.bounds.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;
        Transform t = sr.transform;
        t.localPosition = new Vector3(center.x, center.y, 0f);
        t.localRotation = Quaternion.identity;
        t.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
    }
}
