using UnityEngine;

/// <summary>
/// 맵 곳곳에 배치되는 노란색 빛나는 삼각형 샤드(코인).
/// 플레이어 접촉 시 샤드 수량 증가, 경쾌한 차임 사운드 및 이펙트 출력 후 제거됩니다.
/// </summary>
public class Shard : MonoBehaviour
{
    [Header("Value")]
    [Tooltip("획득 시 지급되는 샤드(코인) 수량")]
    public int shardValue = 1;

    [Header("Visual & Motion")]
    [Tooltip("초당 자전 회전 속도 (도/초)")]
    public float rotateSpeed = 180f;

    [Tooltip("상하 부유 진폭 (둥둥 떠다니는 높이)")]
    public float floatAmplitude = 0.15f;

    [Tooltip("상하 부유 주기 속도")]
    public float floatFrequency = 3.5f;

    [Header("Glow")]
    public Color glowColor = new Color(1f, 0.85f, 0.2f, 0.9f);
    [Tooltip("샤드 크기 대비 글로우 지름")]
    public float glowSize = 3.2f;
    public float glowPulseSpeed = 4f;
    [Range(0f, 0.5f)] public float glowPulseAmount = 0.12f;

    [Header("Pickup")]
    [Tooltip("플레이어 중심과 샤드 중심 사이 거리가 이 값 이하면 획득 (콜라이더보다 넉넉한 판정)")]
    public float pickupRadius = 0.9f;

    [Header("Obstacle Clearance")]
    [Tooltip("이 반경 안에 장애물(히트박스/니어미스 영역)이 있으면 화면에 들어오기 전에 제거")]
    public float obstacleClearance = 0.6f;

    private static readonly Collider2D[] overlapBuffer = new Collider2D[16];
    private static readonly ContactFilter2D AllCollidersFilter = ContactFilter2D.noFilter; // 트리거 포함

    private static PlayerController player;
    private Vector3 lastPlayerPos;
    private bool hasLastPlayerPos;

    private SpriteRenderer glow;
    private float glowBaseSize;

    private float startY;
    private float floatPhase;
    private bool isCollected = false;

    void Start()
    {
        startY = transform.position.y;
        // 여러 샤드가 동시에 로봇처럼 똑같이 움직이지 않도록 랜덤 위상 부여
        floatPhase = Random.Range(0f, Mathf.PI * 2f);
        CreateGlow();
    }

    /// <summary>샤드 뒤에 노란 글로우를 깝니다 (원형이라 회전해도 모양 변화 없음)</summary>
    private void CreateGlow()
    {
        var body = GetComponentInChildren<SpriteRenderer>();
        var go = new GameObject("ShardGlow");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = ShieldVisual.SoftGlowSprite;
        glow.color = glowColor;

        float size = 1f;
        if (body != null)
        {
            glow.sortingLayerID = body.sortingLayerID;
            glow.sortingOrder = body.sortingOrder - 1;
            // 로컬 공간 기준 샤드 크기
            if (body.sprite != null)
            {
                Vector3 s = body.sprite.bounds.size;
                Vector3 bodyScale = body.transform == transform ? Vector3.one : body.transform.localScale;
                size = Mathf.Max(s.x * bodyScale.x, s.y * bodyScale.y);
            }
        }
        glowBaseSize = size * glowSize;
        go.transform.localScale = new Vector3(glowBaseSize, glowBaseSize, 1f);
    }

    void Update()
    {
        if (isCollected) return;

        // 0. 화면 밖(오른쪽)에 있는 동안 장애물과 겹치면 조용히 제거 (화면 안에서는 사라지지 않음)
        if (IsOffscreenAhead() && OverlapsObstacle())
        {
            Destroy(gameObject);
            return;
        }

        // 1. 반짝이며 천천히 회전
        transform.Rotate(0f, 0f, rotateSpeed * Time.deltaTime);

        // 2. 부드러운 상하 부유 운동 (플로팅)
        float newY = startY + Mathf.Sin(Time.time * floatFrequency + floatPhase) * floatAmplitude;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);

        // 글로우 맥박
        if (glow != null)
        {
            float p = 1f + Mathf.Sin(Time.time * glowPulseSpeed + floatPhase) * glowPulseAmount;
            glow.transform.localScale = new Vector3(glowBaseSize * p, glowBaseSize * p, 1f);
        }

        // 3. 넉넉한 거리 판정 (회전하는 삼각형 콜라이더 모서리 사이로 빠져나가거나, 빠른 이동으로 지나치는 경우 보완)
        if (CheckPickup()) return;

        // 4. 카메라 왼쪽으로 지나가면 자동 정리
        if (Camera.main != null && transform.position.x < Camera.main.transform.position.x - 15f)
        {
            Destroy(gameObject);
        }
    }

    private bool CheckPickup()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing) { hasLastPlayerPos = false; return false; }
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null || player.IsEntering) { hasLastPlayerPos = false; return false; }

        Vector3 p = player.transform.position;
        Vector3 from = hasLastPlayerPos ? lastPlayerPos : p;
        lastPlayerPos = p;
        hasLastPlayerPos = true;

        // 이번 프레임 플레이어 이동 구간(선분)과 샤드 사이 최단 거리
        Vector2 a = from, b = p, c = transform.position;
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
        if ((a + ab * t - c).sqrMagnitude > pickupRadius * pickupRadius) return false;

        Collect();
        return true;
    }

    private bool IsOffscreenAhead()
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return false;
        float halfWidth = cam.orthographicSize * cam.aspect;
        return transform.position.x > cam.transform.position.x + halfWidth + 1f;
    }

    private bool OverlapsObstacle()
    {
        int count = Physics2D.OverlapCircle(transform.position, obstacleClearance, AllCollidersFilter, overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            var col = overlapBuffer[i];
            if (col == null || col.transform.IsChildOf(transform)) continue;
            if (col.GetComponentInParent<Obstacle>() != null || col.GetComponentInParent<ObstacleKillZone>() != null)
                return true;
        }
        return false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected) return;

        // 플레이어 접촉 감지
        if (other.GetComponent<PlayerController>() != null || other.CompareTag("Player"))
        {
            Collect();
        }
    }

    private void Collect()
    {
        isCollected = true;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.CollectShard(shardValue);
        }

        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.PlayShardCollect();
        }

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.SpawnShardCollectEffect(transform.position);
        }

        Destroy(gameObject);
    }
}
