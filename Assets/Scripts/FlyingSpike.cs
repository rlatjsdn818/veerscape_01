using UnityEngine;

/// <summary>
/// 전방에서 날아오는 가시.
/// 1) 경고: 화면 오른쪽 끝에 "!" 표시 + 날아올 높이에 가로 선이 깜빡임 (가시는 화면 밖에서 대기)
/// 2) 발사: 경고 시간이 끝나면 그 선을 따라 왼쪽으로 빠르게 날아옴
/// ObstacleSpawner 가 가시 프리팹에 이 컴포넌트를 붙이고 Init 으로 높이/시간/속도를 넘겨줍니다.
/// </summary>
[RequireComponent(typeof(Obstacle))]
public class FlyingSpike : MonoBehaviour
{
    [Tooltip("경고 표시 시간 (초)")]
    public float warningTime = 1f;
    [Tooltip("날아오는 속도 (화면 기준, 월드 단위/초)")]
    public float flySpeed = 10f;
    [Tooltip("경고 선 / 느낌표 색")]
    public Color warningColor = new Color(1f, 0.2f, 0.2f, 1f);
    [Tooltip("경고 선 두께 (월드 단위)")]
    public float lineThickness = 0.07f;
    [Tooltip("느낌표 표시 크기 (월드 단위)")]
    public float markSize = 0.9f;

    [Header("Trail")]
    [Tooltip("날아올 때 꼬리 색 (기본)")]
    public Color trailColor = new Color(1f, 0.15f, 0.15f, 0.9f);
    [Tooltip("장애물이 검정 실루엣인 단계(DISTORT/VOID 등)에서의 꼬리 색")]
    public Color silhouetteTrailColor = new Color(1f, 1f, 1f, 0.9f);
    public float trailTime = 0.3f;
    public float trailWidth = 0.32f;

    private float targetY;
    private float timer;
    private bool flying;
    private GameManager gm;
    private Camera cam;
    private SpriteRenderer line, mark;

    private static Sprite pixelSprite, markSprite;

    public void Init(float y, float warning, float speed)
    {
        targetY = y;
        warningTime = warning;
        flySpeed = speed;
    }

    void Start()
    {
        gm = GameManager.Instance;
        cam = Camera.main;
        timer = warningTime;
        CreateIndicators();
        FollowScreenEdge();
        if (SFXManager.Instance != null) SFXManager.Instance.PlayWarning(); // "!" 경고와 함께 경고음
    }

    void OnDestroy()
    {
        DestroyIndicators();
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing) return;

        if (!flying)
        {
            timer -= Time.deltaTime;
            FollowScreenEdge();
            UpdateIndicators();
            if (timer <= 0f)
            {
                flying = true;
                DestroyIndicators();
                CreateTrail();
            }
        }
        else
        {
            // 월드에서 왼쪽으로 이동 (카메라는 오른쪽으로 가므로 화면상으로는 스크롤 속도 + flySpeed)
            transform.position += Vector3.left * flySpeed * Time.deltaTime;
        }
    }

    /// <summary>경고 중: 가시는 화면 오른쪽 바깥, 선/느낌표는 화면에 고정</summary>
    private void FollowScreenEdge()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float camX = cam.transform.position.x;
        float halfW = cam.orthographicSize * cam.aspect;

        transform.position = new Vector3(camX + halfW + 1.5f, targetY, transform.position.z);

        if (line != null)
        {
            line.transform.position = new Vector3(camX, targetY, 0f);
            line.transform.localScale = new Vector3(halfW * 2f, lineThickness, 1f);
        }
        if (mark != null)
        {
            mark.transform.position = new Vector3(camX + halfW - markSize * 0.75f, targetY, 0f);
            mark.transform.localScale = new Vector3(markSize, markSize, 1f);
        }
    }

    private void UpdateIndicators()
    {
        // 발사가 가까워질수록 빠르게 깜빡임
        float t = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, warningTime));
        float freq = Mathf.Lerp(4f, 14f, t);
        float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * freq * Mathf.PI * 2f);

        if (line != null)
        {
            var c = warningColor;
            c.a = Mathf.Lerp(0.15f, 0.55f, blink) * Mathf.Lerp(0.6f, 1f, t);
            line.color = c;
        }
        if (mark != null)
        {
            var c = Color.white;
            c.a = Mathf.Lerp(0.55f, 1f, blink);
            mark.color = c;
        }
    }

    /// <summary>발사 순간 꼬리(TrailRenderer) 추가. 실루엣 단계면 흰색, 아니면 빨간색</summary>
    private void CreateTrail()
    {
        var tr = gameObject.AddComponent<TrailRenderer>();
        tr.sharedMaterial = TrailAssets.LineMaterial;
        tr.time = trailTime;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = trailWidth;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        tr.numCapVertices = 2;
        tr.sortingOrder = -1; // 가시 뒤 (배경 산보다는 앞)

        var style = ObstacleZoneStyle.Instance;
        Color c = (style != null && style.IsActive) ? silhouetteTrailColor : trailColor;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
    }

    private void CreateIndicators()
    {
        line = NewRenderer("FlyingSpikeWarningLine", PixelSprite, 1);
        mark = NewRenderer("FlyingSpikeWarningMark", MarkSprite(warningColor), 7);
    }

    private SpriteRenderer NewRenderer(string name, Sprite sprite, int order)
    {
        // 장애물 자식이 아님 (실루엣/깨짐 연출 대상에서 제외)
        var go = new GameObject(name);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        return r;
    }

    private void DestroyIndicators()
    {
        if (line != null) Destroy(line.gameObject);
        if (mark != null) Destroy(mark.gameObject);
        line = mark = null;
    }

    // ───────────── 경고 표시용 스프라이트 (코드로 생성) ─────────────

    private static Sprite PixelSprite
    {
        get
        {
            if (pixelSprite == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply(false, true);
                pixelSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
                pixelSprite.hideFlags = HideFlags.DontSave;
            }
            return pixelSprite;
        }
    }

    /// <summary>빨간 원 안에 흰 느낌표 (지름 1 유닛)</summary>
    private static Sprite MarkSprite(Color circle)
    {
        if (markSprite != null) return markSprite;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f - half, fy = y + 0.5f - half;
                float d = Mathf.Sqrt(fx * fx + fy * fy);
                float aCircle = Mathf.Clamp01(half - 2f - d + 0.5f);

                // 느낌표: 위쪽 막대 + 아래 점
                float bar = Box(fx, fy - 10f, 9f, 30f);
                float dot = Mathf.Clamp01(10f - Mathf.Sqrt(fx * fx + (fy + 33f) * (fy + 33f)) + 0.5f);
                float ex = Mathf.Max(bar, dot);

                Color c = Color.Lerp(circle, Color.white, ex);
                c.a = aCircle;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        markSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        markSprite.hideFlags = HideFlags.DontSave;
        return markSprite;
    }

    /// <summary>둥근 모서리 막대 (중심 0,0 / 반폭 hw / 반높이 hh) 안쪽 정도</summary>
    private static float Box(float x, float y, float hw, float hh)
    {
        float dx = Mathf.Abs(x) - hw;
        float dy = Mathf.Abs(y) - hh;
        float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return Mathf.Clamp01(0.5f - (outside + inside));
    }
}
