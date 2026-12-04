using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 장애물 하나를 단색 실루엣 + 테두리로 바꿔 그립니다 (ObstacleZoneStyle 이 붙이고 켜고 끔).
/// 테두리는 스프라이트 복사본 8개를 사방으로 살짝 밀어서 뒤에 깔아 만듭니다.
/// </summary>
public class ObstacleSilhouette : MonoBehaviour
{
    /// <summary>테두리용 복사본 오브젝트 이름 (깨짐 연출 등에서 제외할 때 사용)</summary>
    public const string OutlineName = "SilhouetteOutline";

    private class Entry
    {
        public SpriteRenderer src;
        public Material originalMaterial;
        public SpriteRenderer[] outlines;
    }

    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private readonly List<Entry> entries = new List<Entry>();
    private float width;
    private bool active;

    public void Enable(Material fill, Material outline, float outlineWidth)
    {
        width = outlineWidth;
        if (active) return;
        active = true;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.gameObject.name == OutlineName) continue;

            var e = new Entry { src = sr, originalMaterial = sr.sharedMaterial, outlines = new SpriteRenderer[Directions.Length] };
            sr.sharedMaterial = fill;

            for (int i = 0; i < Directions.Length; i++)
            {
                var go = new GameObject(OutlineName);
                go.layer = sr.gameObject.layer;
                go.transform.SetParent(sr.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sharedMaterial = outline;
                r.sortingLayerID = sr.sortingLayerID;
                r.sortingOrder = sr.sortingOrder - 1; // 실루엣 뒤에
                e.outlines[i] = r;
            }
            entries.Add(e);
        }
        Sync();
    }

    public void Disable()
    {
        if (!active) return;
        active = false;
        foreach (var e in entries)
        {
            if (e.src != null) e.src.sharedMaterial = e.originalMaterial;
            foreach (var r in e.outlines)
                if (r != null) Destroy(r.gameObject);
        }
        entries.Clear();
    }

    void LateUpdate()
    {
        if (active) Sync();
    }

    /// <summary>원본 스프라이트 상태(교체/크기/투명도)를 테두리 복사본에 맞춤</summary>
    private void Sync()
    {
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
                r.sprite = src.sprite;
                r.enabled = src.enabled;
                r.drawMode = src.drawMode;
                if (src.drawMode != SpriteDrawMode.Simple) r.size = src.size;
                r.flipX = src.flipX;
                r.flipY = src.flipY;
                r.color = new Color(1f, 1f, 1f, src.color.a);

                Vector2 d = Directions[i] * width;
                r.transform.localPosition = new Vector3(d.x / sx, d.y / sy, 0f);
            }
        }
    }
}
