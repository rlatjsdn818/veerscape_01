using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 트레일 스타일 목록.
/// 스타일 자체(색, 파티클, 번개 등)는 TrailController 에서 코드로 만들어지므로
/// 별도 에셋/프리팹 없이 동작합니다.
/// </summary>
public static class TrailStyles
{
    public const string Default = "default";
    public const string Fire = "fire";
    public const string Electric = "electric";
    public const string Rainbow = "rainbow";
    public const string Hearts = "hearts";

    public readonly struct Info
    {
        public readonly string id;
        public readonly string displayName;
        public Info(string id, string displayName) { this.id = id; this.displayName = displayName; }
    }

    /// <summary>커스터마이즈 창에 나오는 순서</summary>
    public static readonly Info[] All =
    {
        new Info(Default,  "Default"),
        new Info(Fire,     "Fire"),
        new Info(Electric, "Electric"),
        new Info(Rainbow,  "Rainbow"),
        new Info(Hearts,   "Hearts"),
    };

    public static bool IsValid(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < All.Length; i++) if (All[i].id == id) return true;
        return false;
    }
}

/// <summary>
/// 선택된 트레일 스타일 보관/저장 (PlayerPrefs). 씬에 따로 붙일 필요 없음.
/// </summary>
public static class TrailStyleManager
{
    private const string PrefKey = "SelectedTrailStyle";
    private static string current;

    /// <summary>트레일 스타일이 바뀌었을 때 (새 스타일 ID)</summary>
    public static event Action<string> OnStyleChanged;

    public static string CurrentId
    {
        get
        {
            if (current == null)
            {
                string saved = PlayerPrefs.GetString(PrefKey, TrailStyles.Default);
                current = TrailStyles.IsValid(saved) ? saved : TrailStyles.Default;
            }
            return current;
        }
    }

    public static bool IsSelected(string id) => CurrentId == id;

    public static void Select(string id)
    {
        if (!TrailStyles.IsValid(id)) id = TrailStyles.Default;
        if (id == CurrentId) return;

        current = id;
        PlayerPrefs.SetString(PrefKey, id);
        PlayerPrefs.Save();
        OnStyleChanged?.Invoke(id);
    }
}

/// <summary>
/// 트레일용 텍스처/머티리얼/미리보기 스프라이트를 런타임에 생성하고 캐시합니다.
/// (이미지 파일 없이 코드로 그림)
/// </summary>
public static class TrailAssets
{
    private static Texture2D softDot;
    private static Texture2D heart;
    private static Material lineMaterial;
    private static readonly Dictionary<Texture2D, Material> particleMaterials = new Dictionary<Texture2D, Material>();
    private static readonly Dictionary<string, Sprite> previews = new Dictionary<string, Sprite>();

    // ───────────────────── Shader / Material ─────────────────────

    private static Shader FindSpriteShader()
    {
        // Sprites/Default 는 GraphicsSettings 의 Always Included 목록에 있어서 빌드에서도 찾을 수 있음
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        return s;
    }

    public static Material GetParticleMaterial(Texture2D tex)
    {
        if (tex == null) return null;
        if (particleMaterials.TryGetValue(tex, out var m) && m != null) return m;
        Shader shader = FindSpriteShader();
        if (shader == null) return null;
        m = new Material(shader) { name = "Trail_" + tex.name, mainTexture = tex, hideFlags = HideFlags.DontSave };
        particleMaterials[tex] = m;
        return m;
    }

    /// <summary>텍스처 없는(흰색) 라인용 머티리얼 — 버텍스 컬러만 사용</summary>
    public static Material LineMaterial
    {
        get
        {
            if (lineMaterial == null)
            {
                Shader shader = FindSpriteShader();
                if (shader != null) lineMaterial = new Material(shader) { name = "Trail_Line", hideFlags = HideFlags.DontSave };
            }
            return lineMaterial;
        }
    }

    // ───────────────────── Particle textures ─────────────────────

    /// <summary>가운데가 밝고 가장자리가 부드럽게 사라지는 점</summary>
    public static Texture2D SoftDot
    {
        get
        {
            if (softDot == null)
            {
                const int N = 64;
                softDot = NewTexture(N, "SoftDot");
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f;
                    float dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smoothstep
                    px[y * N + x] = new Color(1f, 1f, 1f, a);
                }
                softDot.SetPixels(px);
                softDot.Apply(false, true);
            }
            return softDot;
        }
    }

    /// <summary>하트 모양 (흰색, 파티클 색으로 물들임)</summary>
    public static Texture2D Heart
    {
        get
        {
            if (heart == null)
            {
                const int N = 64;
                heart = NewTexture(N, "Heart");
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // 4x4 슈퍼샘플링으로 가장자리 부드럽게
                    float cover = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float u = (x + (sx + 0.5f) / 4f) / N * 2.6f - 1.3f;
                        float v = (y + (sy + 0.5f) / 4f) / N * 2.6f - 1.25f;
                        if (InsideHeart(u, v)) cover += 1f / 16f;
                    }
                    px[y * N + x] = new Color(1f, 1f, 1f, cover);
                }
                heart.SetPixels(px);
                heart.Apply(false, true);
            }
            return heart;
        }
    }

    private static bool InsideHeart(float x, float y)
    {
        // (x² + y² - 1)³ - x² y³ <= 0
        float a = x * x + y * y - 1f;
        return a * a * a - x * x * y * y * y <= 0f;
    }

    private static Texture2D NewTexture(int size, string name)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
    }

    // ───────────────────── Preview sprites (커스터마이즈 창 아이콘) ─────────────────────

    public static Sprite GetPreview(string id)
    {
        if (previews.TryGetValue(id, out var s) && s != null) return s;
        s = BuildPreview(id);
        previews[id] = s;
        return s;
    }

    private const int P = 256;           // 미리보기 해상도
    private const float StreakX0 = 18f;  // 꼬리 시작
    private const float StreakX1 = 196f; // 머리(공 위치)
    private const float CenterY = 128f;

    private static Sprite BuildPreview(string id)
    {
        var px = new Color[P * P]; // 투명으로 시작
        var rng = new System.Random(id.GetHashCode());

        switch (id)
        {
            case TrailStyles.Fire:
                DrawStreak(px, 30f, u => Color.Lerp(new Color(0.55f, 0.06f, 0.03f), new Color(1f, 0.55f, 0.1f), Mathf.Clamp01(u * 1.6f)),
                           u => u > 0.62f ? Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.95f, 0.65f), (u - 0.62f) / 0.38f) : (Color?)null,
                           u => Mathf.Pow(u, 0.9f), wobble: 5f, wobbleFreq: 3.5f);
                for (int i = 0; i < 14; i++)
                {
                    float u = (float)rng.NextDouble();
                    float x = Mathf.Lerp(StreakX0 + 20, StreakX1 - 10, u);
                    float y = CenterY + (float)(rng.NextDouble() * 2 - 1) * 26f * u + 10f + (float)rng.NextDouble() * 20f;
                    DrawDisc(px, x, y, 2.5f + 4f * (float)rng.NextDouble(), new Color(1f, 0.75f, 0.25f, 0.9f * u + 0.1f));
                }
                break;

            case TrailStyles.Electric:
                DrawStreak(px, 16f, u => Color.Lerp(new Color(0.1f, 0.25f, 0.9f), new Color(0.5f, 0.9f, 1f), u), null, u => u);
                for (int b = 0; b < 2; b++)
                {
                    var pts = new List<Vector2>();
                    int segs = 9;
                    for (int i = 0; i <= segs; i++)
                    {
                        float u = i / (float)segs;
                        float x = Mathf.Lerp(StreakX1, StreakX0 + 25f, u);
                        float y = CenterY + (i == 0 ? 0f : (float)(rng.NextDouble() * 2 - 1) * (12f + 26f * u));
                        pts.Add(new Vector2(x, y));
                    }
                    DrawPolyline(px, pts, 9f, new Color(0.3f, 0.7f, 1f, 0.35f)); // glow
                    DrawPolyline(px, pts, 3.2f, new Color(0.85f, 0.97f, 1f, 1f)); // core
                }
                break;

            case TrailStyles.Rainbow:
                DrawStreak(px, 26f, u => Color.HSVToRGB(Mathf.Repeat(0.85f - u * 0.85f, 1f), 0.8f, 1f), null, u => Mathf.Pow(u, 0.7f));
                break;

            case TrailStyles.Hearts:
                DrawStreak(px, 22f, u => Color.Lerp(new Color(0.95f, 0.35f, 0.6f), new Color(1f, 0.75f, 0.88f), u), null, u => u * 0.85f);
                DrawHeart(px, 70f, 172f, 17f, new Color(1f, 0.45f, 0.7f, 0.85f));
                DrawHeart(px, 120f, 84f, 22f, new Color(1f, 0.6f, 0.8f, 0.95f));
                DrawHeart(px, 150f, 168f, 13f, new Color(1f, 0.7f, 0.85f, 1f));
                DrawHeart(px, 40f, 100f, 11f, new Color(1f, 0.5f, 0.75f, 0.6f));
                break;

            default:
                // 회색 카드 위에서도 보이도록 어두운 테두리를 먼저 깔고 흰 줄기
                DrawStreak(px, 30f, u => new Color(0.35f, 0.35f, 0.4f), null, u => u * 0.55f);
                DrawStreak(px, 24f, u => Color.white, null, u => Mathf.Min(1f, u * 1.1f));
                break;
        }

        // 공 (머리)
        DrawDisc(px, StreakX1, CenterY, 36f, new Color(0.75f, 0.75f, 0.78f, 1f));
        DrawDisc(px, StreakX1, CenterY, 32f, new Color(0.96f, 0.96f, 0.97f, 1f));

        var tex = NewTexture(P, "TrailPreview_" + id);
        tex.SetPixels(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, P, P), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    /// <summary>꼬리(u=0) → 머리(u=1)로 굵어지는 줄기</summary>
    private static void DrawStreak(Color[] px, float maxHalfWidth, Func<float, Color> colorAt, Func<float, Color?> coreColorAt,
                                   Func<float, float> alphaAt, float wobble = 0f, float wobbleFreq = 0f)
    {
        for (int x = Mathf.FloorToInt(StreakX0); x <= Mathf.CeilToInt(StreakX1); x++)
        {
            float u = Mathf.InverseLerp(StreakX0, StreakX1, x);
            float half = Mathf.Lerp(1.5f, maxHalfWidth, Mathf.Pow(u, 0.8f));
            float cy = CenterY + wobble * u * Mathf.Sin(u * wobbleFreq * Mathf.PI * 2f);
            Color baseC = colorAt(u);
            Color? core = coreColorAt?.Invoke(u);
            float alpha = Mathf.Clamp01(alphaAt(u));

            for (int y = Mathf.FloorToInt(cy - half - 2); y <= Mathf.CeilToInt(cy + half + 2); y++)
            {
                float d = Mathf.Abs(y + 0.5f - cy);
                float edge = Mathf.Clamp01(half - d + 0.5f);
                if (edge <= 0f) continue;
                Color c = baseC;
                if (core.HasValue) c = Color.Lerp(core.Value, baseC, Mathf.Clamp01(d / half * 1.3f));
                c.a = alpha * edge;
                Blend(px, x, y, c);
            }
        }
    }

    private static void DrawDisc(Color[] px, float cx, float cy, float r, Color col)
    {
        for (int y = Mathf.FloorToInt(cy - r - 1); y <= Mathf.CeilToInt(cy + r + 1); y++)
        for (int x = Mathf.FloorToInt(cx - r - 1); x <= Mathf.CeilToInt(cx + r + 1); x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float a = Mathf.Clamp01(r - d + 0.5f);
            if (a <= 0f) continue;
            Color c = col; c.a *= a;
            Blend(px, x, y, c);
        }
    }

    private static void DrawHeart(Color[] px, float cx, float cy, float size, Color col)
    {
        for (int y = Mathf.FloorToInt(cy - size * 1.4f); y <= Mathf.CeilToInt(cy + size * 1.4f); y++)
        for (int x = Mathf.FloorToInt(cx - size * 1.4f); x <= Mathf.CeilToInt(cx + size * 1.4f); x++)
        {
            float cover = 0f;
            for (int s = 0; s < 4; s++)
            {
                float u = (x + 0.25f + 0.5f * (s & 1) - cx) / size;
                float v = (y + 0.25f + 0.5f * (s >> 1) - cy) / size + 0.1f;
                if (InsideHeart(u, v)) cover += 0.25f;
            }
            if (cover <= 0f) continue;
            Color c = col; c.a *= cover;
            Blend(px, x, y, c);
        }
    }

    private static void DrawPolyline(Color[] px, List<Vector2> pts, float width, Color col)
    {
        float half = width * 0.5f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            int minX = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half - 1), maxX = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half + 1);
            int minY = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half - 1), maxY = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half + 1);
            Vector2 ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 0.0001f);
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float d = Vector2.Distance(p, a + ab * t);
                float cov = Mathf.Clamp01(half - d + 0.5f);
                if (cov <= 0f) continue;
                // 세그먼트 이음매에서 두 번 칠해지는 것 방지: 이미 더 진하면 건너뜀 (max 블렌딩)
                int idx = y * P + x;
                if (x < 0 || y < 0 || x >= P || y >= P) continue;
                Color c = col; c.a *= cov;
                Color dst = px[idx];
                float outA = Mathf.Max(dst.a, c.a);
                Color rgb = Color.Lerp(dst, c, c.a);
                rgb.a = outA;
                px[idx] = rgb;
            }
        }
    }

    /// <summary>알파 "over" 합성</summary>
    private static void Blend(Color[] px, int x, int y, Color src)
    {
        if (x < 0 || y < 0 || x >= P || y >= P) return;
        int i = y * P + x;
        Color dst = px[i];
        float outA = src.a + dst.a * (1f - src.a);
        if (outA <= 0f) return;
        Color o = (src * src.a + dst * dst.a * (1f - src.a)) / outA;
        o.a = outA;
        px[i] = o;
    }
}
