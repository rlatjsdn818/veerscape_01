using System;
using UnityEngine;

/// <summary>
/// 플레이어가 눌렀을 때(클릭/탭) 나오는 파티클 종류 목록. 첫 번째("default" = 흰색)는 무료.
/// 실제 이펙트는 VFXManager 가 고르고, 여기서는 목록 / 선택 저장 / 미리보기 아이콘만 다룹니다.
/// 미리보기 아이콘은 런타임에 코드로 그립니다 (이미지 파일 없음).
/// </summary>
public static class ClickEffects
{
    public const string Default = "default";   // 하얀색
    public const string Yellow = "yellow";     // 기존 노란색
    public const string Blood = "blood";       // 피 터짐
    public const string Fire = "fire";         // 불 터짐
    public const string Electric = "electric"; // 전기 터짐
    public const string Diamond = "diamond";   // 보라색 빛나는 마름모

    /// <summary>커스터마이즈 창에 나오는 순서</summary>
    public static readonly string[] All = { Default, Yellow, Blood, Fire, Electric, Diamond };

    public static bool IsValid(string id) => Array.IndexOf(All, id) >= 0;

    // ───────────────────── 파티클 텍스처 ─────────────────────

    private static Texture2D diamondTex;

    /// <summary>빛나는 마름모 (흰색 + 은은한 빛번짐, 파티클 색으로 물들임)</summary>
    public static Texture2D DiamondTexture
    {
        get
        {
            if (diamondTex != null) return diamondTex;
            const int N = 64;
            diamondTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "ClickDiamond", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Abs(u) / 0.42f + Mathf.Abs(v) / 0.82f;    // 1 = 마름모 가장자리
                float core = Mathf.Clamp01((1f - d) * 18f);                // 선명한 몸통
                float glow = Mathf.Clamp01(1f - (d - 1f) / 0.6f);          // 바깥 빛번짐
                glow = glow * glow * 0.45f;
                px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Max(core, glow));
            }
            diamondTex.SetPixels(px);
            diamondTex.Apply(false, true);
            return diamondTex;
        }
    }

    // ───────────────────── 미리보기 아이콘 ─────────────────────

    private static readonly System.Collections.Generic.Dictionary<string, Sprite> previews =
        new System.Collections.Generic.Dictionary<string, Sprite>();

    public static Sprite GetPreview(string id)
    {
        if (!IsValid(id)) return null;
        if (previews.TryGetValue(id, out var s) && s != null) return s;
        s = BuildPreview(id);
        previews[id] = s;
        return s;
    }

    private const int P = 128;
    private const float C = P * 0.5f;

    private static Sprite BuildPreview(string id)
    {
        var px = new Color[P * P];
        var rng = new System.Random(id.GetHashCode());

        switch (id)
        {
            case Yellow:
                DrawBurst(px, new Color(1f, 0.82f, 0.2f), new Color(1f, 0.97f, 0.7f), outline: false);
                break;

            case Blood:
            {
                var red = new Color(0.72f, 0.04f, 0.07f, 1f);
                var dark = new Color(0.45f, 0.02f, 0.04f, 1f);
                // 가운데 뭉친 덩어리
                Disc(px, C, C, 22f, dark);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + 0.3f;
                    Disc(px, C + Mathf.Cos(a) * 14f, C + Mathf.Sin(a) * 14f, 13f, red);
                }
                // 사방으로 튄 핏방울 (길쭉한 방울 + 작은 점)
                for (int i = 0; i < 9; i++)
                {
                    float a = i / 9f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.4f;
                    float r0 = 26f, r1 = 40f + (float)rng.NextDouble() * 12f;
                    TaperLine(px, Dir(a, r0), Dir(a, r1), 9f, 4f, red);
                    Disc(px, Dir(a, r1 + 8f).x, Dir(a, r1 + 8f).y, 3f + (float)rng.NextDouble() * 3f, red);
                }
                Disc(px, C - 7f, C + 8f, 6f, new Color(1f, 0.45f, 0.45f, 0.6f)); // 반짝임
                break;
            }

            case Fire:
            {
                var outer = new Color(0.95f, 0.32f, 0.05f, 1f);
                var mid = new Color(1f, 0.62f, 0.12f, 1f);
                var core = new Color(1f, 0.95f, 0.6f, 1f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f + 0.2f;
                    float len = 50f + (i % 2) * 8f;
                    TaperLine(px, Dir(a, 12f), Dir(a, len), 20f, 2f, outer);
                    TaperLine(px, Dir(a, 12f), Dir(a, len - 12f), 11f, 1.5f, mid);
                }
                Disc(px, C, C, 22f, mid);
                Disc(px, C, C, 14f, core);
                break;
            }

            case Electric:
            {
                var glow = new Color(0.2f, 0.5f, 1f, 0.45f);
                var bolt = new Color(0.8f, 0.94f, 1f, 1f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + 0.15f;
                    var pts = new Vector2[5];
                    for (int k = 0; k < pts.Length; k++)
                    {
                        float r = Mathf.Lerp(12f, 58f, k / (float)(pts.Length - 1));
                        float side = k == 0 ? 0f : ((k % 2 == 0) ? 1f : -1f) * (5f + (float)rng.NextDouble() * 5f);
                        Vector2 p = Dir(a, r);
                        p += new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * side;
                        pts[k] = p;
                    }
                    for (int k = 0; k < pts.Length - 1; k++) TaperLine(px, pts[k], pts[k + 1], 10f, 7f, glow);
                    for (int k = 0; k < pts.Length - 1; k++) TaperLine(px, pts[k], pts[k + 1], 4.5f - k * 0.6f, 4f - k * 0.6f, bolt);
                }
                Disc(px, C, C, 17f, new Color(0.3f, 0.6f, 1f, 0.6f));
                Disc(px, C, C, 11f, bolt);
                break;
            }

            case Diamond:
            {
                var glow = new Color(0.62f, 0.25f, 1f, 0.35f);
                var body = new Color(0.68f, 0.32f, 1f, 1f);
                var shine = new Color(0.92f, 0.78f, 1f, 1f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + Mathf.PI / 6f;
                    Vector2 p = Dir(a, 40f);
                    Rhombus(px, p.x, p.y, 13f, 22f, a, glow);
                    Rhombus(px, p.x, p.y, 7f, 14f, a, body);
                    Rhombus(px, p.x, p.y, 3f, 6f, a, shine);
                }
                Rhombus(px, C, C, 22f, 32f, Mathf.PI / 2f, glow);
                Rhombus(px, C, C, 13f, 22f, Mathf.PI / 2f, body);
                Rhombus(px, C, C, 6f, 10f, Mathf.PI / 2f, shine);
                break;
            }

            default: // 하얀색: 밝은 카드 위에서도 보이도록 회색 테두리
                DrawBurst(px, Color.white, Color.white, outline: true);
                break;
        }

        var tex = new Texture2D(P, P, TextureFormat.RGBA32, false)
        {
            name = "ClickPreview_" + id, wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        tex.SetPixels(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, P, P), new Vector2(0.5f, 0.5f), P);
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    /// <summary>가운데 원 + 8방향 빛줄기 (기본 / 노란색)</summary>
    private static void DrawBurst(Color[] px, Color ray, Color center, bool outline)
    {
        var edge = new Color(0.45f, 0.45f, 0.5f, 1f);
        for (int pass = outline ? 0 : 1; pass < 2; pass++)
        {
            float grow = pass == 0 ? 3f : 0f;
            Color rc = pass == 0 ? edge : ray;
            Color cc = pass == 0 ? edge : center;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                float r1 = i % 2 == 0 ? 56f : 46f;
                TaperLine(px, Dir(a, 24f), Dir(a, r1), 9f + grow * 2f, 3f + grow * 2f, rc);
            }
            Disc(px, C, C, 15f + grow, cc);
        }
    }

    private static Vector2 Dir(float angle, float r) => new Vector2(C + Mathf.Cos(angle) * r, C + Mathf.Sin(angle) * r);

    private static void Disc(Color[] px, float cx, float cy, float r, Color col)
    {
        for (int y = Mathf.FloorToInt(cy - r - 1); y <= Mathf.CeilToInt(cy + r + 1); y++)
        for (int x = Mathf.FloorToInt(cx - r - 1); x <= Mathf.CeilToInt(cx + r + 1); x++)
        {
            float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
            float a = Mathf.Clamp01(r - d + 0.5f);
            if (a > 0f) { Color c = col; c.a *= a; Blend(px, x, y, c); }
        }
    }

    /// <summary>a → b 로 굵기가 w0 → w1 로 변하는 선 (끝이 둥근)</summary>
    private static void TaperLine(Color[] px, Vector2 a, Vector2 b, float w0, float w1, Color col)
    {
        float m = Mathf.Max(w0, w1) * 0.5f + 1f;
        Vector2 ab = b - a;
        float len2 = Mathf.Max(ab.sqrMagnitude, 0.0001f);
        int minX = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - m), maxX = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + m);
        int minY = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - m), maxY = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + m);
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            float d = Vector2.Distance(p, a + ab * t);
            float half = Mathf.Lerp(w0, w1, t) * 0.5f;
            float cov = Mathf.Clamp01(half - d + 0.5f);
            if (cov > 0f) { Color c = col; c.a *= cov; BlendMax(px, x, y, c); }
        }
    }

    /// <summary>angle 방향(뾰족한 끝)으로 길이 halfLen, 폭 halfWidth 인 마름모</summary>
    private static void Rhombus(Color[] px, float cx, float cy, float halfWidth, float halfLen, float angle, Color col)
    {
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
        float m = Mathf.Max(halfWidth, halfLen) + 1f;
        for (int y = Mathf.FloorToInt(cy - m); y <= Mathf.CeilToInt(cy + m); y++)
        for (int x = Mathf.FloorToInt(cx - m); x <= Mathf.CeilToInt(cx + m); x++)
        {
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            float along = dx * cos + dy * sin, across = -dx * sin + dy * cos;
            float d = Mathf.Abs(along) / halfLen + Mathf.Abs(across) / halfWidth; // 1 = 가장자리
            float cov = Mathf.Clamp01((1f - d) * Mathf.Min(halfWidth, halfLen) + 0.5f);
            if (cov > 0f) { Color c = col; c.a *= cov; Blend(px, x, y, c); }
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

    /// <summary>선 이음매가 두 번 칠해지지 않도록, 같은 선끼리는 더 진한 쪽만 남김</summary>
    private static void BlendMax(Color[] px, int x, int y, Color src)
    {
        if (x < 0 || y < 0 || x >= P || y >= P) return;
        int i = y * P + x;
        Color dst = px[i];
        Color rgb = Color.Lerp(dst, src, src.a);
        rgb.a = Mathf.Max(dst.a, src.a);
        px[i] = rgb;
    }
}

/// <summary>
/// 선택된 클릭 파티클 보관/저장 (PlayerPrefs). 씬에 따로 붙일 필요 없음.
/// </summary>
public static class ClickEffectManager
{
    private const string PrefKey = "SelectedClickEffect";
    private static string current;

    /// <summary>클릭 파티클이 바뀌었을 때 (새 ID)</summary>
    public static event Action<string> OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    public static string CurrentId
    {
        get
        {
            if (current == null)
            {
                string saved = PlayerPrefs.GetString(PrefKey, ClickEffects.Default);
                current = ClickEffects.IsValid(saved) ? saved : ClickEffects.Default;
            }
            return current;
        }
    }

    public static bool IsSelected(string id) => CurrentId == id;

    public static void Select(string id)
    {
        if (!ClickEffects.IsValid(id)) id = ClickEffects.Default;
        if (id == CurrentId) return;

        current = id;
        PlayerPrefs.SetString(PrefKey, id);
        PlayerPrefs.Save();
        OnChanged?.Invoke(id);
    }
}
