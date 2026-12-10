using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fever 동안 화면 오른쪽에서 왼쪽으로 "-" 모양 바람 줄기가 빠르게 지나가게 해서 속도감을 줍니다.
/// 줄기는 카메라 기준으로 움직이므로 실제 이동 속도와 상관없이 항상 빠르게 보입니다.
/// GameManagers 에 붙이세요.
/// </summary>
public class FeverSpeedLines : MonoBehaviour
{
    [Tooltip("초당 생성 개수")]
    public float spawnRate = 45f;
    [Tooltip("줄기 길이 (월드 단위, 최소~최대)")]
    public Vector2 length = new Vector2(0.8f, 2.8f);
    [Tooltip("줄기 두께 (월드 단위, 최소~최대)")]
    public Vector2 thickness = new Vector2(0.03f, 0.07f);
    [Tooltip("왼쪽으로 날아가는 속도 (화면 기준, 최소~최대)")]
    public Vector2 speed = new Vector2(30f, 55f);
    [Tooltip("진하기 (최소~최대)")]
    public Vector2 alpha = new Vector2(0.25f, 0.65f);
    public Color color = Color.white;
    [Tooltip("장애물보다 앞, 플레이어(5)보다 뒤")]
    public int sortingOrder = 4;

    private class Line { public SpriteRenderer sr; public float x, y, speed, len, a; public bool alive; }
    private readonly List<Line> pool = new List<Line>();
    private FeverSystem fever;
    private Camera cam;
    private Sprite sprite;
    private float spawnAcc;
    private bool on;

    void Start()
    {
        cam = Camera.main;
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnFeverChanged += HandleFever;
        var tex = new Texture2D(1, 1) { filterMode = FilterMode.Bilinear };
        tex.SetPixel(0, 0, Color.white); tex.Apply();
        sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    void OnDestroy()
    {
        if (fever != null) fever.OnFeverChanged -= HandleFever;
    }

    private void HandleFever(bool isOn) { on = isOn; }

    void LateUpdate()
    {
        if (cam == null) { cam = Camera.main; if (cam == null) return; }
        float dt = Time.deltaTime;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;

        if (on)
        {
            spawnAcc += spawnRate * dt;
            while (spawnAcc >= 1f) { spawnAcc -= 1f; Spawn(halfW, halfH); }
        }

        foreach (var l in pool)
        {
            if (!l.alive) continue;
            l.x -= l.speed * dt;
            if (l.x < -halfW - l.len) { l.alive = false; l.sr.enabled = false; continue; }
            // 화면 양 끝에서 살짝 흐려짐
            float edge = Mathf.Clamp01((halfW - Mathf.Abs(l.x)) / (halfW * 0.25f));
            l.sr.color = new Color(color.r, color.g, color.b, l.a * edge);
            l.sr.transform.position = new Vector3(c.x + l.x, c.y + l.y, 0f);
        }
    }

    private void Spawn(float halfW, float halfH)
    {
        Line l = null;
        foreach (var p in pool) if (!p.alive) { l = p; break; }
        if (l == null)
        {
            var go = new GameObject("FeverSpeedLine");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            l = new Line { sr = sr };
            pool.Add(l);
        }
        l.len = Random.Range(length.x, length.y);
        l.speed = Random.Range(speed.x, speed.y);
        l.a = Random.Range(alpha.x, alpha.y);
        l.x = halfW + l.len;
        l.y = Random.Range(-halfH * 0.9f, halfH * 0.9f);
        l.sr.transform.localScale = new Vector3(l.len, Random.Range(thickness.x, thickness.y), 1f);
        l.sr.enabled = true;
        l.alive = true;
    }
}
