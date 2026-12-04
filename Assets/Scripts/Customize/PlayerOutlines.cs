using System;
using UnityEngine;

/// <summary>
/// 플레이어 공 테두리(Outline) 색 목록. 첫 번째("default")는 테두리 없음(무료).
/// 미리보기 아이콘은 런타임에 코드로 만듭니다 (이미지 파일 없음).
/// </summary>
public static class PlayerOutlines
{
    public const string Default = "default";

    public readonly struct Info
    {
        public readonly string id;
        public readonly Color color;
        public Info(string id, Color color) { this.id = id; this.color = color; }
    }

    /// <summary>커스터마이즈 창에 나오는 순서 (첫 칸 = 테두리 없음)</summary>
    public static readonly Info[] All =
    {
        new Info(Default,  Color.clear),
        new Info("white",  Color.white),
        new Info("red",    new Color(0.95f, 0.15f, 0.15f)),
        new Info("blue",   new Color(0.2f, 0.45f, 1f)),
        new Info("yellow", new Color(1f, 0.88f, 0.15f)),
        new Info("green",  new Color(0.2f, 0.85f, 0.3f)),
        new Info("pink",   new Color(1f, 0.45f, 0.75f)),
        new Info("purple", new Color(0.6f, 0.3f, 0.95f)),
        new Info("black",  Color.black),
    };

    public static bool IsValid(string id) => IndexOf(id) >= 0;

    public static int IndexOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i;
        return -1;
    }

    /// <summary>테두리 색 (테두리 없음이면 알파 0)</summary>
    public static Color GetColor(string id)
    {
        int i = IndexOf(id);
        return i >= 0 ? All[i].color : Color.clear;
    }

    private static Sprite[] previews;

    /// <summary>미리보기: 색이 칠해진 원 (테두리 없음 = 빈 원). 흰색/검정도 보이도록 가장자리에 옅은 테두리</summary>
    public static Sprite GetPreview(string id)
    {
        int i = IndexOf(id);
        if (i < 0) return null;
        if (previews == null) previews = new Sprite[All.Length];
        if (previews[i] == null) previews[i] = BuildPreview(All[i].color, All[i].id == Default);
        return previews[i];
    }

    private static Sprite BuildPreview(Color fill, bool empty)
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        var px = new Color32[size * size];
        float half = size * 0.5f;
        float rOuter = half - 4f;      // 원 바깥
        float ring = 6f;               // 가장자리 띠 두께
        Color edge = new Color(0.35f, 0.35f, 0.35f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                float aOuter = Mathf.Clamp01(rOuter - d + 0.5f);            // 원 안쪽
                float inEdge = Mathf.Clamp01(d - (rOuter - ring) + 0.5f);   // 가장자리 띠
                Color c;
                if (empty)
                {
                    c = edge;
                    c.a = aOuter * inEdge;                                   // 테두리만 있는 빈 원
                }
                else
                {
                    c = Color.Lerp(fill, edge, inEdge * 0.6f);
                    c.a = aOuter;
                }
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }
}

/// <summary>
/// 선택된 테두리 색 보관/저장 (PlayerPrefs). 씬에 따로 붙일 필요 없음.
/// </summary>
public static class PlayerOutlineManager
{
    private const string PrefKey = "SelectedPlayerOutline";
    private static string current;

    /// <summary>테두리 색이 바뀌었을 때 (새 ID)</summary>
    public static event Action<string> OnOutlineChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    public static string CurrentId
    {
        get
        {
            if (current == null)
            {
                string saved = PlayerPrefs.GetString(PrefKey, PlayerOutlines.Default);
                current = PlayerOutlines.IsValid(saved) ? saved : PlayerOutlines.Default;
            }
            return current;
        }
    }

    public static bool IsSelected(string id) => CurrentId == id;

    public static void Select(string id)
    {
        if (!PlayerOutlines.IsValid(id)) id = PlayerOutlines.Default;
        if (id == CurrentId) return;

        current = id;
        PlayerPrefs.SetString(PrefKey, id);
        PlayerPrefs.Save();
        OnOutlineChanged?.Invoke(id);
    }
}
