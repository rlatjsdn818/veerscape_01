using UnityEngine;

/// <summary>
/// 플레이어 쉴드. 보유 개수(ShieldInventory, 최대 3)만큼 노란 글로우를 두르고,
/// 장애물 킬존에 닿으면 죽는 대신 쉴드 1개를 소모해서 그 장애물을 깨뜨립니다.
/// Player 오브젝트에 붙이세요.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerShield : MonoBehaviour
{
    [Header("Glow")]
    public Color glowColor = new Color(1f, 0.85f, 0.25f, 1f);
    [Tooltip("공 지름 대비 글로우 지름 (쉴드 1개 기준)")]
    public float glowSize = 2f;
    [Tooltip("쉴드가 1개 늘 때마다 커지는 비율")]
    public float sizePerShield = 0.18f;
    public float baseAlpha = 0.45f;
    public float alphaPerShield = 0.18f;
    public float pulseSpeed = 5f;
    [Range(0f, 0.5f)] public float pulseAmount = 0.1f;

    [Header("Break")]
    [Tooltip("막아낸 직후 추가 충돌을 무시하는 시간 (같은 장애물 콜라이더 여러 개에 연속 소모 방지)")]
    public float graceTime = 0.3f;
    public float hitStopDuration = 0.06f;
    public float shakeIntensity = 0.2f;
    public float shakeDuration = 0.22f;
    [Tooltip("장애물 스프라이트를 몇 x 몇 조각으로 깨뜨릴지")]
    [Range(1, 5)] public int shatterGrid = 3;
    public float shatterSpeed = 7f;
    public float shatterLifetime = 0.7f;

    private SpriteRenderer body;
    private SpriteRenderer glow;
    private GameManager gm;
    private CameraController cam;
    private float graceTimer;
    private float flashTimer;

    public int Count => ShieldInventory.Count;

    void Start()
    {
        gm = GameManager.Instance;
        body = GetComponent<SpriteRenderer>();
        cam = FindAnyObjectByType<CameraController>();
        if (gm != null) gm.OnGameStart += HandleGameStart;
        CreateGlow();
    }

    void OnDestroy()
    {
        if (gm != null) gm.OnGameStart -= HandleGameStart;
    }

    void HandleGameStart()
    {
        graceTimer = 0f;
        flashTimer = 0f;
    }

    private void CreateGlow()
    {
        var go = new GameObject("ShieldGlow");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = ShieldVisual.GlowSprite;
        glow.color = glowColor;
        glow.enabled = false;
        if (body != null)
        {
            glow.sortingLayerID = body.sortingLayerID;
            glow.sortingOrder = body.sortingOrder - 2; // 공과 공 테두리(Outline) 뒤에
        }
    }

    void Update()
    {
        if (graceTimer > 0f) graceTimer -= Time.unscaledDeltaTime;
        if (flashTimer > 0f) flashTimer -= Time.unscaledDeltaTime;
        UpdateGlow();
    }

    private void UpdateGlow()
    {
        if (glow == null) return;

        int count = Count;
        bool alive = gm == null || gm.CurrentState != GameManager.GameState.GameOver;
        bool bodyVisible = body == null || body.enabled;
        // 방금 깨진 쉴드 잔상: 개수가 0이 되어도 잠깐 번쩍이고 사라짐
        bool show = alive && bodyVisible && (count > 0 || flashTimer > 0f);
        glow.enabled = show;
        if (!show) return;

        float ballDiameter = 1f;
        if (body != null && body.sprite != null) ballDiameter = body.sprite.bounds.size.x;

        int n = Mathf.Max(1, count);
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;
        float flash = Mathf.Clamp01(flashTimer / 0.25f);

        float size = ballDiameter * glowSize * (1f + sizePerShield * (n - 1)) * (pulse + flash * 0.5f);
        glow.transform.localScale = new Vector3(size, size, 1f);
        glow.transform.localRotation = Quaternion.identity;

        var c = glowColor;
        c.a = Mathf.Clamp01((count > 0 ? baseAlpha + alphaPerShield * (n - 1) : 0f) + flash * 0.8f);
        glow.color = c;
    }

    /// <summary>
    /// 킬존 충돌 시 호출. 쉴드가 있으면 1개 소모 + 장애물 파괴 후 true (죽지 않음).
    /// 막아낸 직후(grace) 의 추가 충돌도 true.
    /// </summary>
    public bool TryAbsorb(Collider2D hit)
    {
        if (graceTimer > 0f)
        {
            BreakObstacle(hit); // 같은 순간 겹친 다른 장애물도 함께 깨뜨림
            return true;
        }
        if (!ShieldInventory.TryConsume()) return false;

        graceTimer = graceTime;
        flashTimer = 0.25f;
        BreakObstacle(hit);

        if (cam != null) cam.Shake(shakeIntensity, shakeDuration);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayShieldBreak();
        if (gm != null && hitStopDuration > 0f) gm.TriggerHitStop(hitStopDuration);
        return true;
    }

    private void BreakObstacle(Collider2D hit)
    {
        if (hit == null) return;
        var obstacle = hit.GetComponentInParent<Obstacle>();
        GameObject root = obstacle != null ? obstacle.gameObject : hit.gameObject;
        if (root == null || !root.activeInHierarchy) return;

        float scroll = gm != null ? gm.CurrentScrollSpeed : 0f;
        ObstacleShatter.Shatter(root, transform.position, shatterGrid, shatterSpeed, shatterLifetime, scroll);
        root.SetActive(false); // 즉시 충돌 판정에서 빠지도록
        Destroy(root);
    }
}
