using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 장애물 하나를 단계별 스타일(단색/명암 채우기 + 테두리 + 색 어긋남/떨림/반짝임)로 바꿔 그립니다.
/// ObstacleZoneStyle 이 붙이고 켜고 끕니다.
/// 테두리는 스프라이트 복사본 8개를 사방으로 살짝 밀어서 뒤에 깔아 만듭니다.
/// 떨림/색 어긋남은 복사본만 움직이므로 실제 충돌 판정은 그대로입니다.
/// </summary>
public class ObstacleSilhouette : MonoBehaviour
{
    /// <summary>테두리용 복사본 오브젝트 이름 (깨짐 연출 등에서 제외할 때 사용)</summary>
    public const string OutlineName = "SilhouetteOutline";

    private class Entry
    {
        public SpriteRenderer src;
        public Material originalMaterial;
        public Sprite originalSprite;
        public Color originalColor;
        public SpriteRenderer[] outlines;
        public SpriteRenderer[] splits; // 색 어긋남 (2개) 없으면 null
    }

    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private readonly List<Entry> entries = new List<Entry>();
    private ObstacleZoneStyle.ZoneStyle style;
    private bool active;

    // 떨림/반짝임 상태
    private Vector2 jitterOffset, splitJitterA, splitJitterB;
    private float jitterTimer, flash, phase;

    public void Enable(ObstacleZoneStyle.ZoneStyle s)
    {
        if (active && style == s) return;
        if (active) Disable();
        style = s;
        active = true;
        phase = Random.value * 10f;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.gameObject.name == OutlineName || sr.gameObject.name == "FeverGlow") continue;

            var e = new Entry { src = sr, originalMaterial = sr.sharedMaterial, originalSprite = sr.sprite, originalColor = sr.color, outlines = new SpriteRenderer[Directions.Length] };
            if (s.keepOriginalFill)
            {
                // 그림 그대로 + 구간 색 덧칠 없이 (흰색), 지정된 그림은 바꿔 끼움
                sr.color = new Color(1f, 1f, 1f, sr.color.a);
                Sprite swap = FindSwap(s, sr.sprite);
                if (swap != null) sr.sprite = swap;
            }
            else sr.sharedMaterial = s.fillMat;

            for (int i = 0; i < Directions.Length; i++)
                e.outlines[i] = MakeCopy(sr, s.outlineMat, sr.sortingOrder - 1); // 실루엣 뒤에

            if (s.splitOffset > 0f && s.splitMatA != null && s.splitMatB != null)
                e.splits = new[] { MakeCopy(sr, s.splitMatA, sr.sortingOrder - 2), MakeCopy(sr, s.splitMatB, sr.sortingOrder - 2) };

            entries.Add(e);
        }
        Sync();
    }

    private static Sprite FindSwap(ObstacleZoneStyle.ZoneStyle s, Sprite current)
    {
        if (s.spriteSwaps == null || current == null) return null;
        foreach (var w in s.spriteSwaps)
            if (w != null && w.from == current && w.to != null) return w.to;
        return null;
    }

    private SpriteRenderer MakeCopy(SpriteRenderer sr, Material mat, int order)
    {
        var go = new GameObject(OutlineName);
        go.layer = sr.gameObject.layer;
        go.transform.SetParent(sr.transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = mat;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = order;
        return r;
    }

    public void Disable()
    {
        if (!active) return;
        active = false;
        foreach (var e in entries)
        {
            if (e.src != null)
            {
                e.src.sharedMaterial = e.originalMaterial;
                if (style != null && style.keepOriginalFill)
                {
                    e.src.sprite = e.originalSprite;
                    e.src.color = new Color(e.originalColor.r, e.originalColor.g, e.originalColor.b, e.src.color.a);
                }
            }
            foreach (var r in e.outlines)
                if (r != null) Destroy(r.gameObject);
            if (e.splits != null)
                foreach (var r in e.splits)
                    if (r != null) Destroy(r.gameObject);
        }
        entries.Clear();
        style = null;
    }

    void LateUpdate()
    {
        if (!active || style == null) return;

        // 떨림: 짧은 간격으로 무작위 위치를 새로 뽑음 (매 프레임이면 너무 번잡해서)
        if (style.jitter > 0f || style.splitOffset > 0f)
        {
            jitterTimer -= Time.deltaTime;
            if (jitterTimer <= 0f)
            {
                jitterTimer = Random.Range(0.03f, 0.09f);
                jitterOffset = Random.insideUnitCircle * style.jitter;
                splitJitterA = Random.insideUnitCircle * style.jitter * 1.5f;
                splitJitterB = Random.insideUnitCircle * style.jitter * 1.5f;
            }
        }

        // 반짝임: 가끔 번쩍
        if (style.shimmer > 0f)
        {
            if (Random.value < Time.deltaTime * 0.6f) flash = 1f;
            flash = Mathf.Max(0f, flash - Time.deltaTime * 4f);
        }

        Sync();
    }

    /// <summary>원본 스프라이트 상태(교체/크기/투명도)를 복사본들에 맞춤</summary>
    private void Sync()
    {
        if (style == null) return;
        float outlineAlpha = 1f;
        if (style.shimmer > 0f)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f + phase);
            outlineAlpha = Mathf.Lerp(1f - style.shimmer * 0.6f, 1f, Mathf.Max(wave * 0.6f, flash));
        }

        foreach (var e in entries)
        {
            var src = e.src;
            if (src == null) continue;
            Vector3 ls = src.transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x));
            float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));

            for (int i = 0; i < e.outlines.Length; i++)
            {
                var r = e.outlines[i];
                if (r == null) continue;
                CopyState(src, r, outlineAlpha);
                Vector2 d = Directions[i] * style.outlineWidth + jitterOffset;
                r.transform.localPosition = new Vector3(d.x / sx, d.y / sy, 0f);
            }

            if (e.splits != null)
            {
                for (int i = 0; i < e.splits.Length; i++)
                {
                    var r = e.splits[i];
                    if (r == null) continue;
                    CopyState(src, r, 1f);
                    Vector2 d = new Vector2(i == 0 ? -style.splitOffset : style.splitOffset, 0f) + (i == 0 ? splitJitterA : splitJitterB);
                    r.transform.localPosition = new Vector3(d.x / sx, d.y / sy, 0f);
                }
            }
        }
    }

    private static void CopyState(SpriteRenderer src, SpriteRenderer r, float alpha)
    {
        r.sprite = src.sprite;
        r.enabled = src.enabled;
        r.drawMode = src.drawMode;
        if (src.drawMode != SpriteDrawMode.Simple) r.size = src.size;
        r.flipX = src.flipX;
        r.flipY = src.flipY;
        r.color = new Color(1f, 1f, 1f, src.color.a * alpha);
    }
}
