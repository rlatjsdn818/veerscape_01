using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 지정한 단계(기본 FRACTURE)에서 배경에 깨진 유리 같은 삼각형 조각들이 떠다니게 합니다.
/// - 반투명한 유리 면 + 밝은 테두리, 거리감(가까울수록 크고 선명, 빠름)
/// - 천천히 돌며 흘러가다가, 가끔 한 조각에 금이 가서 세 조각으로 쪼개져 흩어짐
/// 단계에 들어오면 서서히 나타나고, 벗어나면 서서히 사라집니다. GameManagers 에 붙여 두세요.
/// </summary>
public class FloatingGlassShards : MonoBehaviour
{
    [Header("When")]
    [Tooltip("조각이 나타나는 단계 이름")]
    public string[] zones = { "FRACTURE" };
    [Tooltip("나타나고 사라지는 데 걸리는 시간(초)")]
    public float fadeTime = 0.1f; // 단계 전환 회색 화면에 가려진 동안 바로 바뀌도록 짧게

    [Header("Look")]
    [Tooltip("동시에 떠 있는 조각 수")]
    [Min(1)] public int shardCount = 26;
    [Tooltip("조각 크기 범위 (월드 단위)")]
    public Vector2 sizeRange = new Vector2(0.5f, 2.4f);
    [Tooltip("유리 면 색 (알파 = 투명도)")]
    public Color fillColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("테두리 색")]
    public Color edgeColor = new Color(0.05f, 0.03f, 0.08f, 0.85f);
    [Tooltip("테두리 두께 (조각 크기 대비)")]
    [Range(0.01f, 0.2f)] public float edgeWidth = 0.05f;
    [Tooltip("그리는 순서 (구름 -10 보다 앞, 산 -4 보다 뒤)")]
    public int sortingOrder = -6;

    [Header("Motion")]
    [Tooltip("왼쪽으로 흘러가는 속도 범위 (가까운 조각일수록 빠름)")]
    public Vector2 driftSpeed = new Vector2(0.3f, 1.6f);
    [Tooltip("회전 속도 범위 (도/초)")]
    public Vector2 spinSpeed = new Vector2(8f, 45f);
    [Tooltip("조각이 쪼개지는 간격(초) 범위")]
    public Vector2 crackInterval = new Vector2(0.8f, 2.2f);

    private class Shard
    {
        public Transform t;
        public MeshRenderer mr;
        public Vector2 vel;
        public float spin, depth, life = -1f, age;  // life < 0 = 계속 떠 있음, >= 0 = 쪼개진 파편(수명)
        public Vector2[] local = new Vector2[3];   // 로컬 꼭짓점
    }

    private readonly List<Shard> shards = new List<Shard>();
    private GameManager gm;
    private Camera cam;
    private Vector3 lastCam;
    private Material mat;
    private float visibility, crackTimer;
    private bool active;

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnZoneChanged += HandleZoneChanged;
            gm.OnGameStart += HandleGameStart;
        }
        mat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnZoneChanged -= HandleZoneChanged;
            gm.OnGameStart -= HandleGameStart;
        }
        ClearAll();
    }

    private void HandleGameStart()
    {
        active = false;
        visibility = 0f;
        ClearAll();
    }

    private void HandleZoneChanged(string zone)
    {
        bool on = false;
        foreach (var z in zones)
            if (string.Equals(z, zone, System.StringComparison.OrdinalIgnoreCase)) { on = true; break; }
        if (on && !active) { crackTimer = Random.Range(crackInterval.x, crackInterval.y); }
        active = on;
    }

    void Update()
    {
        if (cam == null) { cam = Camera.main; if (cam != null) lastCam = cam.transform.position; }
        if (cam == null) return;

        float dt = Time.deltaTime;
        bool playing = gm == null || gm.CurrentState != GameManager.GameState.Title;
        bool show = active && playing;
        visibility = Mathf.MoveTowards(visibility, show ? 1f : 0f, dt / Mathf.Max(0.01f, fadeTime));

        Vector3 camPos = cam.transform.position;
        Vector3 camDelta = camPos - lastCam;
        lastCam = camPos;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;

        if (visibility <= 0f)
        {
            if (shards.Count > 0) ClearAll();
            return;
        }

        // 개수 유지 (처음엔 화면 전체에, 이후엔 오른쪽 밖에서 들어오게)
        int alive = 0;
        foreach (var s in shards) if (s.life < 0f) alive++;
        bool initial = shards.Count == 0;
        for (int i = alive; i < shardCount; i++)
            SpawnFloating(camPos, halfW, halfH, initial);

        // 가끔 하나가 깨짐
        crackTimer -= dt;
        if (crackTimer <= 0f && show)
        {
            crackTimer = Random.Range(crackInterval.x, crackInterval.y);
            CrackRandom(camPos, halfW);
        }

        for (int i = shards.Count - 1; i >= 0; i--)
        {
            var s = shards[i];
            if (s.t == null) { shards.RemoveAt(i); continue; }

            // 카메라와 같이 움직이되 깊이만큼 덜 움직임 (패럴랙스) + 자체 흐름
            Vector3 p = s.t.position;
            p.x += camDelta.x * (1f - s.depth * 0.35f) + s.vel.x * dt;
            p.y += camDelta.y + s.vel.y * dt;
            s.t.position = p;
            s.t.Rotate(0f, 0f, s.spin * dt);

            float alpha = visibility * Mathf.Lerp(0.35f, 1f, s.depth);
            if (s.life >= 0f)
            {
                s.age += dt;
                s.vel *= 1f - 0.8f * dt; // 파편은 튀었다가 감속
                alpha *= 1f - Mathf.Clamp01(s.age / s.life);
                if (s.age >= s.life) { Destroy(s.t.gameObject); shards.RemoveAt(i); continue; }
            }
            SetAlpha(s, alpha);

            if (p.x < camPos.x - halfW - 3f || Mathf.Abs(p.y - camPos.y) > halfH + 4f)
            {
                Destroy(s.t.gameObject);
                shards.RemoveAt(i);
            }
        }
    }

    // ───────────────────────────── 생성 ─────────────────────────────

    private void SpawnFloating(Vector3 camPos, float halfW, float halfH, bool anywhere)
    {
        float depth = Random.value;
        float size = Mathf.Lerp(sizeRange.x, sizeRange.y, depth * 0.7f + Random.value * 0.3f);
        var pts = RandomTriangle(size);
        float x = anywhere ? camPos.x + Random.Range(-halfW - 1f, halfW + 1f) : camPos.x + halfW + Random.Range(1f, 4f);
        float y = camPos.y + Random.Range(-halfH + 0.5f, halfH - 0.5f);
        var s = Create(pts, new Vector3(x, y, 0f), Random.Range(0f, 360f), depth);
        s.vel = new Vector2(-Mathf.Lerp(driftSpeed.x, driftSpeed.y, depth), Random.Range(-0.25f, 0.25f));
        s.spin = (Random.value < 0.5f ? -1f : 1f) * Random.Range(spinSpeed.x, spinSpeed.y) * Mathf.Lerp(0.5f, 1f, depth);
    }

    /// <summary>화면 안의 큰 조각 하나를, 안쪽 한 점에서 세 조각으로 쪼갬</summary>
    private void CrackRandom(Vector3 camPos, float halfW)
    {
        Shard target = null;
        float best = 0f;
        foreach (var s in shards)
        {
            if (s.life >= 0f || s.t == null) continue;
            if (Mathf.Abs(s.t.position.x - camPos.x) > halfW) continue;
            float score = s.depth + Random.value * 0.5f;
            if (score > best) { best = score; target = s; }
        }
        if (target == null) return;

        // 월드 꼭짓점
        var w = new Vector2[3];
        for (int k = 0; k < 3; k++) w[k] = target.t.TransformPoint(target.local[k]);
        // 안쪽 임의의 점
        float a = Random.Range(0.2f, 0.6f), b = Random.Range(0.2f, 0.6f);
        if (a + b > 0.9f) { a *= 0.6f; b *= 0.6f; }
        Vector2 p = w[0] + (w[1] - w[0]) * a + (w[2] - w[0]) * b;

        for (int k = 0; k < 3; k++)
        {
            Vector2 A = w[k], B = w[(k + 1) % 3];
            Vector2 c = (A + B + p) / 3f;
            var piece = Create(new[] { A - c, B - c, p - c }, c, 0f, target.depth);
            Vector2 dir = (c - p).normalized;
            piece.vel = target.vel + dir * Random.Range(1.2f, 2.6f);
            piece.spin = (Random.value < 0.5f ? -1f : 1f) * Random.Range(60f, 160f);
            piece.life = Random.Range(1.4f, 2.4f);
        }
        Destroy(target.t.gameObject);
        shards.Remove(target);
    }

    private Vector2[] RandomTriangle(float size)
    {
        // 길쭉하거나 뾰족한 유리 조각 느낌이 나도록 불규칙한 삼각형
        float a0 = Random.Range(0f, Mathf.PI * 2f);
        var v = new Vector2[3];
        for (int k = 0; k < 3; k++)
        {
            float ang = a0 + k * Mathf.PI * 2f / 3f + Random.Range(-0.6f, 0.6f);
            float r = size * Random.Range(0.35f, 0.7f);
            v[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
        }
        return v;
    }

    private Shard Create(Vector2[] local, Vector3 pos, float rotDeg, float depth)
    {
        var go = new GameObject("GlassShard");
        go.transform.SetParent(transform, true);
        go.transform.position = new Vector3(pos.x, pos.y, 5f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.sortingOrder = sortingOrder;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mf.mesh = BuildMesh(local);

        var s = new Shard { t = go.transform, mr = mr, depth = depth };
        local.CopyTo(s.local, 0);
        shards.Add(s);
        return s;
    }

    /// <summary>유리 면(가운데) + 테두리 띠, 정점 색으로 그림. 한 꼭짓점 쪽이 더 밝아 반짝이는 느낌</summary>
    private Mesh BuildMesh(Vector2[] o)
    {
        Vector2 c = (o[0] + o[1] + o[2]) / 3f;
        float scale = 0f;
        foreach (var v in o) scale = Mathf.Max(scale, (v - c).magnitude);
        float shrink = 1f - Mathf.Clamp01(edgeWidth * 3f);
        var inner = new Vector2[3];
        for (int k = 0; k < 3; k++) inner[k] = c + (o[k] - c) * shrink;

        var verts = new Vector3[9];
        var cols = new Color[9];
        for (int k = 0; k < 3; k++)
        {
            verts[k] = o[k];              // 바깥 (테두리)
            verts[3 + k] = inner[k];      // 안쪽 (테두리 안쪽 경계)
            verts[6 + k] = inner[k];      // 유리 면
            cols[k] = edgeColor;
            cols[3 + k] = edgeColor * new Color(1f, 1f, 1f, 0.6f);
            Color f = fillColor;
            if (k == 0) f = Color.Lerp(fillColor, edgeColor, 0.2f); // 반짝이는 꼭짓점
            cols[6 + k] = f;
        }
        var tris = new List<int> { 6, 7, 8 };
        for (int k = 0; k < 3; k++)
        {
            int n = (k + 1) % 3;
            tris.AddRange(new[] { k, n, 3 + n, k, 3 + n, 3 + k });
        }
        var m = new Mesh { name = "GlassShard" };
        m.vertices = verts;
        m.colors = cols;
        m.triangles = tris.ToArray(); // Sprites/Default 는 양면(Cull Off) 이라 한 번만 그림
        m.RecalculateBounds();
        return m;
    }

    private void SetAlpha(Shard s, float a)
    {
        var block = new MaterialPropertyBlock();
        s.mr.GetPropertyBlock(block);
        block.SetColor("_Color", new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
        s.mr.SetPropertyBlock(block);
    }

    private void ClearAll()
    {
        foreach (var s in shards) if (s.t != null) Destroy(s.t.gameObject);
        shards.Clear();
    }
}
