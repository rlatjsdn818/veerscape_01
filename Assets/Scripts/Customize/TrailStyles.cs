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
    public const string Melody = "melody";
    public const string Money = "money";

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
        new Info(Melody,   "Melody"),
        new Info(Money,    "Money"),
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
    private static Texture2D note, doubleNote, banknote;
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

    /// <summary>8분음표 (흰색, 파티클 색으로 물들임)</summary>
    public static Texture2D Note => note != null ? note : (note = ShapeTexture("Note", 64, NotePixel));

    /// <summary>빔으로 이어진 16분음표 두 개 (흰색)</summary>
    public static Texture2D DoubleNote => doubleNote != null ? doubleNote : (doubleNote = ShapeTexture("DoubleNote", 64, DoubleNotePixel));

    /// <summary>초록색 지폐 (텍스처 자체에 색이 있음)</summary>
    public static Texture2D Banknote => banknote != null ? banknote : (banknote = ShapeTexture("Banknote", 96, BanknotePixel));

    private static Texture2D ShapeTexture(string name, int n, Func<float, float, Color> pixel)
    {
        var tex = NewTexture(n, name);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            px[y * n + x] = Supersample(pixel, (x + 0.5f) / n, (y + 0.5f) / n, 1f / n);
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    /// <summary>4x4 슈퍼샘플링 (가장자리 부드럽게). 색은 알파 가중 평균</summary>
    private static Color Supersample(Func<float, float, Color> pixel, float u, float v, float cell)
    {
        Color sum = Color.clear;
        float a = 0f;
        for (int sy = 0; sy < 4; sy++)
        for (int sx = 0; sx < 4; sx++)
        {
            Color c = pixel(u + ((sx + 0.5f) / 4f - 0.5f) * cell, v + ((sy + 0.5f) / 4f - 0.5f) * cell);
            sum += c * c.a;
            a += c.a;
        }
        if (a <= 0f) return Color.clear;
        Color o = sum / a;
        o.a = a / 16f;
        return o;
    }

    private static bool InEllipse(float u, float v, float cx, float cy, float rx, float ry, float angleDeg)
    {
        float r = angleDeg * Mathf.Deg2Rad;
        float dx = u - cx, dy = v - cy;
        float x = dx * Mathf.Cos(r) + dy * Mathf.Sin(r);
        float y = -dx * Mathf.Sin(r) + dy * Mathf.Cos(r);
        return (x * x) / (rx * rx) + (y * y) / (ry * ry) <= 1f;
    }

    private static bool InRect(float u, float v, float x0, float y0, float x1, float y1)
        => u >= x0 && u <= x1 && v >= y0 && v <= y1;

    private static Color NotePixel(float u, float v)
    {
        bool head = InEllipse(u, v, 0.37f, 0.24f, 0.17f, 0.115f, 25f);
        bool stem = InRect(u, v, 0.475f, 0.25f, 0.54f, 0.9f);
        // 깃발: 줄기 꼭대기에서 오른쪽 아래로 휘어지며 가늘어짐
        bool flag = false;
        if (u >= 0.53f && u <= 0.8f)
        {
            float t = (u - 0.53f) / 0.27f;
            float top = 0.9f - 0.2f * t - 0.18f * t * t;
            float thick = Mathf.Lerp(0.17f, 0.05f, t);
            flag = v <= top && v >= top - thick;
        }
        return head || stem || flag ? Color.white : Color.clear;
    }

    private static Color DoubleNotePixel(float u, float v)
    {
        bool head1 = InEllipse(u, v, 0.22f, 0.2f, 0.14f, 0.095f, 25f);
        bool head2 = InEllipse(u, v, 0.7f, 0.3f, 0.14f, 0.095f, 25f);
        bool stem1 = InRect(u, v, 0.305f, 0.21f, 0.36f, 0.8f);
        bool stem2 = InRect(u, v, 0.785f, 0.31f, 0.84f, 0.88f);
        // 두 줄기 꼭대기를 잇는 빔 2줄 (16분음표)
        bool beam = false;
        if (u >= 0.305f && u <= 0.84f)
        {
            float t = (u - 0.305f) / (0.84f - 0.305f);
            float top = Mathf.Lerp(0.8f, 0.88f, t);
            beam = (v <= top && v >= top - 0.09f) || (v <= top - 0.15f && v >= top - 0.22f);
        }
        return head1 || head2 || stem1 || stem2 || beam ? Color.white : Color.clear;
    }

    private static Color BanknotePixel(float u, float v)
    {
        // 지폐 = 가로로 긴 직사각형 (텍스처 가운데 띠)
        const float x0 = 0.03f, x1 = 0.97f, y0 = 0.26f, y1 = 0.74f;
        if (!InRect(u, v, x0, y0, x1, y1)) return Color.clear;

        var dark = new Color(0.12f, 0.42f, 0.18f, 1f);
        var body = new Color(0.42f, 0.78f, 0.38f, 1f);
        var light = new Color(0.68f, 0.92f, 0.58f, 1f);

        float edge = Mathf.Min(Mathf.Min(u - x0, x1 - u), Mathf.Min(v - y0, y1 - v));
        if (edge < 0.035f) return dark;                       // 바깥 테두리
        if (edge > 0.06f && edge < 0.075f) return dark;       // 안쪽 장식선

        // 가운데 초상화 자리 (타원) + 테두리
        float ex = (u - 0.5f) / 0.15f, ey = (v - 0.5f) / 0.17f;
        float e = ex * ex + ey * ey;
        if (e <= 1f)
        {
            if (e > 0.72f) return dark;
            // 가운데 "$" 대신 단순한 세로 막대 + 원 (작은 크기에서도 읽히도록)
            if (Mathf.Abs(u - 0.5f) < 0.018f && Mathf.Abs(v - 0.5f) < 0.13f) return dark;
            float sx = (u - 0.5f) / 0.07f, sy = (v - 0.5f) / 0.08f;
            float s = sx * sx + sy * sy;
            if (s > 0.55f && s < 1f) return dark;
            return light;
        }

        // 양쪽 모서리 숫자 자리 (작은 원)
        foreach (var c in new[] { new Vector2(0.15f, 0.62f), new Vector2(0.85f, 0.38f) })
        {
            float dx = (u - c.x) / 0.05f, dy = (v - c.y) / 0.055f;
            if (dx * dx + dy * dy <= 1f) return dark;
        }
        return body;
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

            case TrailStyles.Melody:
                DrawStreak(px, 20f, u => Color.Lerp(new Color(1f, 0.72f, 0.1f), new Color(1f, 0.95f, 0.45f), u), null, u => u * 0.9f,
                           wobble: 14f, wobbleFreq: 1.5f);
                DrawShape(px, NotePixel, 62f, 176f, 52f, -12f, new Color(1f, 0.82f, 0.2f, 0.8f));
                DrawShape(px, DoubleNotePixel, 118f, 70f, 66f, 8f, new Color(1f, 0.88f, 0.3f, 0.95f));
                DrawShape(px, NotePixel, 150f, 186f, 44f, 10f, new Color(1f, 0.93f, 0.5f, 1f));
                break;

            case TrailStyles.Money:
                DrawStreak(px, 22f, u => Color.Lerp(new Color(0.15f, 0.5f, 0.22f), new Color(0.5f, 0.9f, 0.45f), u), null, u => u * 0.85f);
                DrawShape(px, BanknotePixel, 66f, 178f, 78f, 22f, Color.white);
                DrawShape(px, BanknotePixel, 120f, 74f, 92f, -18f, Color.white);
                DrawShape(px, BanknotePixel, 36f, 92f, 56f, 55f, new Color(1f, 1f, 1f, 0.7f));
                DrawShape(px, BanknotePixel, 152f, 190f, 60f, -40f, Color.white);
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

    /// <summary>(u,v)∈[0,1] 모양 함수를 cx,cy 중심, size 크기, angle 회전으로 그림 (tint 곱함)</summary>
    private static void DrawShape(Color[] px, Func<float, float, Color> shape, float cx, float cy, float size, float angleDeg, Color tint)
    {
        float r = angleDeg * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
        float half = size * 0.75f;
        for (int y = Mathf.FloorToInt(cy - half); y <= Mathf.CeilToInt(cy + half); y++)
        for (int x = Mathf.FloorToInt(cx - half); x <= Mathf.CeilToInt(cx + half); x++)
        {
            // 화면 → 모양 로컬 (역회전)
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
            float u = lx / size + 0.5f, v = ly / size + 0.5f;
            if (u < -0.05f || u > 1.05f || v < -0.05f || v > 1.05f) continue;
            Color c = Supersample(shape, u, v, 1f / size);
            if (c.a <= 0f) continue;
            c *= tint;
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
