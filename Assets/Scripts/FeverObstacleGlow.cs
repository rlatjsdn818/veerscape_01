using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fever 동안 화면의 모든 장애물(모든 단계)에 무지개색 테두리를 둘러, 색이 미친 듯이 빠르게 바뀌게 합니다.
/// 장애물 그림은 그대로 두고, 뒤에 스프라이트 복사본 8개를 사방으로 밀어 깔아 테두리를 만듭니다.
/// 실제 장애물/판정은 건드리지 않습니다. Fever 가 끝나면 모두 제거. GameManagers 에 붙이세요.
/// </summary>
public class FeverObstacleGlow : MonoBehaviour
{
    [Tooltip("테두리 두께 (월드 단위). 단계별 기존 테두리보다 살짝 두껍게 해서 바깥에 보이게")]
    public float outlineWidth = 0.08f;
    [Tooltip("무지개 색이 바뀌는 속도 (초당 바퀴 수)")]
    public float rainbowSpeed = 3f;
    [Tooltip("Veerscape/SpriteSolidColor 셰이더 (비우면 장애물 스타일의 것을 사용)")]
    public Shader solidColorShader;

    private const string GlowName = "FeverGlow";

    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private class Entry { public SpriteRenderer src; public SpriteRenderer[] copies; }
    private readonly Dictionary<Obstacle, List<Entry>> outlines = new Dictionary<Obstacle, List<Entry>>();
    private readonly List<Obstacle> toRemove = new List<Obstacle>();
    private FeverSystem fever;
    private GameManager gm;
    private Material mat;
    private bool active;

    void Start()
    {
        gm = GameManager.Instance;
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnFeverChanged += HandleFever;
    }

    void OnDestroy()
    {
        if (fever != null) fever.OnFeverChanged -= HandleFever;
        ClearAll();
        if (mat != null) Destroy(mat);
    }

    private void HandleFever(bool on)
    {
        active = on;
        if (!on) ClearAll();
    }

    void LateUpdate()
    {
        if (!active || gm == null) return;
        if (!EnsureMaterial()) return;

        foreach (var o in gm.ActiveObstacles)
            if (o != null && !outlines.ContainsKey(o)) outlines[o] = Attach(o);

        // 모든 테두리가 같은 재질을 쓰므로 재질 색만 바꾸면 한꺼번에 무지개로 바뀜
        mat.SetColor("_FillColor", Color.HSVToRGB(Mathf.Repeat(Time.time * rainbowSpeed, 1f), 1f, 1f));

        toRemove.Clear();
        foreach (var kv in outlines)
        {
            if (kv.Key == null) { toRemove.Add(kv.Key); continue; }
            foreach (var e in kv.Value) Sync(e);
        }
        foreach (var k in toRemove) outlines.Remove(k);
    }

    private List<Entry> Attach(Obstacle o)
    {
        var list = new List<Entry>();
        foreach (var sr in o.GetComponentsInChildren<SpriteRenderer>(true))
        {
            string n = sr.gameObject.name;
            if (n == GlowName || n == ObstacleSilhouette.OutlineName) continue;
            var e = new Entry { src = sr, copies = new SpriteRenderer[Directions.Length] };
            for (int i = 0; i < Directions.Length; i++)
            {
                var go = new GameObject(GlowName);
                go.layer = sr.gameObject.layer;
                go.transform.SetParent(sr.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sharedMaterial = mat;
                r.sortingLayerID = sr.sortingLayerID;
                r.sortingOrder = sr.sortingOrder - 2; // 단계별 기존 테두리(-1)보다 뒤
                e.copies[i] = r;
            }
            list.Add(e);
        }
        return list;
    }

    private void Sync(Entry e)
    {
        var src = e.src;
        if (src == null) return;
        Vector3 ls = src.transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
        for (int i = 0; i < e.copies.Length; i++)
        {
            var r = e.copies[i];
            if (r == null) continue;
            r.sprite = src.sprite;
            r.enabled = src.enabled;
            r.drawMode = src.drawMode;
            if (src.drawMode != SpriteDrawMode.Simple) r.size = src.size;
            r.flipX = src.flipX;
            r.flipY = src.flipY;
            r.color = new Color(1f, 1f, 1f, src.color.a);
            Vector2 d = Directions[i] * outlineWidth;
            r.transform.localPosition = new Vector3(d.x / sx, d.y / sy, 0f);
        }
    }

    private bool EnsureMaterial()
    {
        if (mat != null) return true;
        Shader sh = solidColorShader;
        if (sh == null && ObstacleZoneStyle.Instance != null) sh = ObstacleZoneStyle.Instance.solidColorShader;
        if (sh == null) sh = Shader.Find("Veerscape/SpriteSolidColor");
        if (sh == null) return false;
        mat = new Material(sh) { name = "FeverRainbowOutline" };
        return true;
    }

    private void ClearAll()
    {
        foreach (var kv in outlines)
            foreach (var e in kv.Value)
                foreach (var r in e.copies)
                    if (r != null) Destroy(r.gameObject);
        outlines.Clear();
    }
}
