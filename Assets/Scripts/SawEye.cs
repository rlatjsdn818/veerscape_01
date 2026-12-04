using UnityEngine;

/// <summary>
/// 톱니바퀴 가운데에 붙는 눈. 톱니가 돌아도 눈은 돌지 않고, 눈동자가 늘 플레이어를 쳐다봅니다. 가끔 깜빡임.
/// (VOID 단계 연출. ObstacleSpawner 가 지정한 단계에서 톱니에 붙입니다.)
/// 눈은 톱니의 자식이 아닌 별도 오브젝트라 실루엣/깨짐 연출에 섞이지 않고, 톱니가 사라지면 같이 사라집니다.
/// </summary>
public class SawEye : MonoBehaviour
{
    [Tooltip("톱니 크기 대비 눈 지름")]
    public float eyeScale = 0.5f;
    [Tooltip("눈동자가 움직일 수 있는 범위 (눈 지름 대비)")]
    public float pupilRange = 0.2f;
    [Tooltip("눈동자가 플레이어 쪽으로 따라가는 속도")]
    public float followSpeed = 10f;
    [Tooltip("깜빡임 간격 (초, 최소~최대)")]
    public Vector2 blinkInterval = new Vector2(1.5f, 4f);
    public float blinkDuration = 0.14f;

    private Transform eyeRoot, pupil;
    private SpriteRenderer scleraRenderer, pupilRenderer;
    private float eyeSize = 0.5f;
    private Vector2 pupilOffset;
    private float blinkTimer, blinkT = -1f;

    private static PlayerController player;
    private static Sprite scleraSprite, pupilSprite;

    void Start()
    {
        var body = GetComponentInChildren<SpriteRenderer>();
        float sawSize = body != null ? Mathf.Max(body.bounds.size.x, body.bounds.size.y) : 1f;
        eyeSize = sawSize * eyeScale;

        eyeRoot = new GameObject("SawEye").transform;
        scleraRenderer = eyeRoot.gameObject.AddComponent<SpriteRenderer>();
        scleraRenderer.sprite = ScleraSprite;

        pupil = new GameObject("SawEyePupil").transform;
        pupil.SetParent(eyeRoot, false);
        pupilRenderer = pupil.gameObject.AddComponent<SpriteRenderer>();
        pupilRenderer.sprite = PupilSprite;
        pupil.localScale = Vector3.one * 0.5f;

        // 톱니의 모든 스프라이트(실루엣 테두리 포함)보다 위에
        int order = 1;
        foreach (var r in GetComponentsInChildren<SpriteRenderer>(true))
            order = Mathf.Max(order, r.sortingOrder + 1);
        if (body != null)
        {
            scleraRenderer.sortingLayerID = body.sortingLayerID;
            pupilRenderer.sortingLayerID = body.sortingLayerID;
        }
        scleraRenderer.sortingOrder = order;
        pupilRenderer.sortingOrder = order + 1;

        blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
        LateUpdate();
    }

    void OnDestroy()
    {
        if (eyeRoot != null) Destroy(eyeRoot.gameObject);
    }

    void OnDisable()
    {
        if (eyeRoot != null) eyeRoot.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (eyeRoot != null) eyeRoot.gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        if (eyeRoot == null) return;

        // 톱니 중심을 따라가되 회전은 하지 않음
        eyeRoot.position = new Vector3(transform.position.x, transform.position.y, transform.position.z);
        eyeRoot.rotation = Quaternion.identity;

        // 깜빡임: 세로로 납작해졌다가 다시 뜸
        float lid = 1f;
        if (blinkT >= 0f)
        {
            blinkT += Time.deltaTime / Mathf.Max(0.01f, blinkDuration);
            lid = Mathf.Abs(1f - 2f * Mathf.Clamp01(blinkT));
            if (blinkT >= 1f) { blinkT = -1f; lid = 1f; }
        }
        else
        {
            blinkTimer -= Time.deltaTime;
            if (blinkTimer <= 0f)
            {
                blinkT = 0f;
                blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
            }
        }
        eyeRoot.localScale = new Vector3(eyeSize, eyeSize * Mathf.Max(0.08f, lid), 1f);

        // 눈동자: 플레이어 방향으로
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        Vector2 target = Vector2.zero;
        if (player != null)
        {
            Vector2 dir = (Vector2)(player.transform.position - eyeRoot.position);
            if (dir.sqrMagnitude > 0.0001f) target = dir.normalized * pupilRange;
        }
        pupilOffset = Vector2.Lerp(pupilOffset, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        pupil.localPosition = new Vector3(pupilOffset.x, pupilOffset.y, 0f);
    }

    // ───────────── 눈 스프라이트 (코드로 생성, 지름 1 유닛) ─────────────

    /// <summary>흰자: 살짝 누런 흰색, 가장자리로 갈수록 붉은 기 + 어두운 테두리</summary>
    private static Sprite ScleraSprite
    {
        get
        {
            if (scleraSprite == null)
                scleraSprite = BuildCircle((r, x, y) =>
                {
                    Color c = Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(0.85f, 0.45f, 0.42f), Mathf.Pow(r, 3f));
                    // 핏줄 몇 가닥
                    float ang = Mathf.Atan2(y, x);
                    float vein = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 7f + r * 6f)), 40f) * Smooth(0.45f, 0.95f, r);
                    c = Color.Lerp(c, new Color(0.75f, 0.1f, 0.1f), vein * 0.8f);
                    c = Color.Lerp(c, new Color(0.1f, 0.05f, 0.05f), Smooth(0.88f, 1f, r));
                    return c;
                });
            return scleraSprite;
        }
    }

    /// <summary>눈동자: 검붉은 홍채 + 검은 동공 + 작은 하이라이트</summary>
    private static Sprite PupilSprite
    {
        get
        {
            if (pupilSprite == null)
                pupilSprite = BuildCircle((r, x, y) =>
                {
                    Color c = Color.Lerp(new Color(0.55f, 0.05f, 0.05f), new Color(0.2f, 0.02f, 0.02f), r);
                    c = Color.Lerp(Color.black, c, Smooth(0.42f, 0.5f, r));
                    float hl = Mathf.Sqrt((x + 0.3f) * (x + 0.3f) + (y - 0.3f) * (y - 0.3f));
                    c = Color.Lerp(c, Color.white, Smooth(0.16f, 0.1f, hl) * 0.8f);
                    return c;
                });
            return pupilSprite;
        }
    }

    /// <summary>셰이더식 smoothstep(edge0, edge1, x): x 가 edge0→edge1 사이에서 0→1 (edge0 > edge1 이면 반대로)</summary>
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Sprite BuildCircle(System.Func<float, float, float, Color> shade)
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f - half) / half, fy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(fx * fx + fy * fy);
                Color c = shade(Mathf.Clamp01(r), fx, fy);
                c.a = Mathf.Clamp01((1f - r) * half * 0.5f);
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
