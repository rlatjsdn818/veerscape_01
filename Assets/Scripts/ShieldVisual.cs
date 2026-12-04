using UnityEngine;

/// <summary>
/// 쉴드 글로우 / 상점 아이콘용 스프라이트를 런타임에 생성합니다 (별도 이미지 파일 없음).
/// </summary>
public static class ShieldVisual
{
    public static readonly Color ShieldYellow = new Color(1f, 0.85f, 0.25f, 1f);

    private static Sprite glowSprite;
    private static Sprite iconSprite;
    private static Sprite softGlowSprite;

    /// <summary>흰색 부드러운 원형 글로우 (중심이 가장 밝고 바깥으로 사라짐). 샤드 등 작은 오브젝트용</summary>
    public static Sprite SoftGlowSprite
    {
        get
        {
            if (softGlowSprite == null) softGlowSprite = BuildSoft(128);
            return softGlowSprite;
        }
    }

    /// <summary>흰색 원형 글로우 (지름 1 유닛). 공 가장자리(반지름 0.5 지점)가 가장 밝고 바깥으로 퍼짐. 색은 SpriteRenderer.color 로 입힘</summary>
    public static Sprite GlowSprite
    {
        get
        {
            if (glowSprite == null) glowSprite = Build(128, false);
            return glowSprite;
        }
    }

    /// <summary>상점 아이콘: 노란 글로우 + 링</summary>
    public static Sprite IconSprite
    {
        get
        {
            if (iconSprite == null) iconSprite = Build(256, true);
            return iconSprite;
        }
    }

    private static Sprite Build(int size, bool icon)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy); // 0 = 중심, 1 = 가장자리

                float a = Glow(r);
                Color c = icon ? ShieldYellow : Color.white;

                if (icon)
                {
                    // 링 (반지름 0.42 ~ 0.52) 을 진하게
                    float ring = 1f - Mathf.Clamp01(Mathf.Abs(r - 0.47f) / 0.05f);
                    ring = Mathf.SmoothStep(0f, 1f, ring);
                    a = Mathf.Max(a * 0.8f, ring);
                    c = Color.Lerp(c, Color.white, ring * 0.35f);
                }

                c.a = Mathf.Clamp01(a);
                pixels[y * size + x] = c;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static Sprite BuildSoft(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float t = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                var c = Color.white;
                c.a = t * t * (3f - 2f * t); // 부드럽게 퍼지는 감쇠
                pixels[y * size + x] = c;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private static float Glow(float r)
    {
        if (r >= 1f) return 0f;
        if (r < 0.5f) return Mathf.Lerp(0.35f, 1f, r / 0.5f);   // 공 안쪽은 은은하게
        float t = 1f - (r - 0.5f) / 0.5f;                       // 바깥으로 부드럽게 사라짐
        return t * t;
    }
}
