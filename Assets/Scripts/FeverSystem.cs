using System;
using UnityEngine;

/// <summary>
/// Fever 게이지 / Fever 모드.
/// - 샤드를 Shards Per Gauge 개 먹을 때마다 게이지 1칸 충전
/// - Near Miss 할 때마다 게이지 1칸 충전 (기본 6칸). 충전 후 10초 동안 추가 충전이 없으면 1칸씩 빠짐.
/// - 게이지가 다 차면 Fever 모드 (10초): 플레이어가 무지갯빛, 모든 장애물을 부수며 통과(무적), 속도 2배, Near Miss 없음.
///   끝나기 3초 전부터 점점 빠르게 깜빡임.
/// - Fever 가 끝나면 3초 동안 깜빡이며 일시 무적 (장애물은 부서지지 않음).
/// GameManagers 오브젝트에 붙이세요.
/// </summary>
public class FeverSystem : MonoBehaviour
{
    public static FeverSystem Instance { get; private set; }

    [Header("Gauge")]
    [Min(1)] public int maxGauge = 8;
    [Tooltip("이 시간(초) 동안 충전이 없으면 1칸 빠짐")]
    public float decayInterval = 10f;
    [Tooltip("샤드를 이만큼 먹을 때마다 게이지 1칸 충전 (0 = 끔)")]
    [Min(0)] public int shardsPerGauge = 5;

    [Header("Fever Mode")]
    public float feverDuration = 10f;
    public float feverSpeedMultiplier = 2f;
    [Tooltip("끝나기 몇 초 전부터 깜빡일지")]
    public float endWarningTime = 3f;
    [Tooltip("무지갯빛 색이 한 바퀴 도는 속도 (초당 바퀴)")]
    public float rainbowSpeed = 1.2f;

    [Header("After Fever")]
    [Tooltip("Fever 종료 후 깜빡이며 무적인 시간")]
    public float postInvincibleTime = 3f;

    [Header("Break")]
    [Tooltip("Fever 중 장애물을 하나 부술 때마다 주는 샤드 수")]
    [Min(0)] public int shardsPerBreak = 1;
    public float shakeIntensity = 0.12f;
    public float shakeDuration = 0.15f;
    [Range(1, 5)] public int shatterGrid = 3;
    public float shatterSpeed = 8f;
    public float shatterLifetime = 0.6f;

    public int Gauge { get; private set; }
    public bool IsFever { get; private set; }
    public bool IsPostFever { get; private set; }
    /// <summary>Fever 남은 비율 (1 → 0)</summary>
    public float FeverRemaining01 => IsFever ? Mathf.Clamp01(feverTimer / Mathf.Max(0.01f, feverDuration)) : 0f;
    /// <summary>Fever 중 / Fever 직후 무적 동안은 Near Miss 를 세지 않음</summary>
    public bool BlocksNearMiss => IsFever || IsPostFever;

    /// <summary>게이지 칸 수가 바뀌었을 때 (현재, 최대)</summary>
    public event Action<int, int> OnGaugeChanged;
    /// <summary>Fever 시작(true) / 종료(false)</summary>
    public event Action<bool> OnFeverChanged;

    private GameManager gm;
    private PlayerController player;
    private SpriteRenderer body;
    private CameraController cam;
    private float decayTimer, feverTimer, postTimer;
    private int shardMilestone; // 이번 판에서 게이지로 바꾼 샤드 묶음 수

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        gm = GameManager.Instance;
        cam = FindAnyObjectByType<CameraController>();
        if (gm != null)
        {
            gm.OnGameStart += HandleGameStart;
            gm.OnGameOver += HandleGameOver;
            gm.OnNearMiss += HandleNearMiss;
            gm.OnShardCollected += HandleShardCollected;
        }
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnGameOver -= HandleGameOver;
            gm.OnNearMiss -= HandleNearMiss;
            gm.OnShardCollected -= HandleShardCollected;
        }
        if (Instance == this) Instance = null;
    }

    private void HandleGameStart()
    {
        StopAll();
        SetGauge(0);
        shardMilestone = 0;
    }

    private void HandleGameOver() => StopAll();

    private void HandleNearMiss(int combo)
    {
        if (BlocksNearMiss) return;
        decayTimer = 0f;
        SetGauge(Gauge + 1);
        if (Gauge >= maxGauge) StartFever();
    }

    private void HandleShardCollected(int total)
    {
        if (shardsPerGauge <= 0) return;
        int reached = total / shardsPerGauge;
        while (shardMilestone < reached)
        {
            shardMilestone++;
            // Fever 중 / 직후 무적에는 게이지가 안 참 (Near Miss 와 같은 규칙). 묶음은 소모됨
            if (BlocksNearMiss || IsFever) continue;
            decayTimer = 0f;
            SetGauge(Gauge + 1);
            if (Gauge >= maxGauge) { StartFever(); }
        }
    }

    private void SetGauge(int value)
    {
        value = Mathf.Clamp(value, 0, maxGauge);
        if (value == Gauge) { OnGaugeChanged?.Invoke(Gauge, maxGauge); return; }
        Gauge = value;
        OnGaugeChanged?.Invoke(Gauge, maxGauge);
    }

    private void StartFever()
    {
        IsFever = true;
        IsPostFever = false;
        feverTimer = feverDuration;
        if (gm != null) gm.FeverSpeedMultiplier = feverSpeedMultiplier;
        OnFeverChanged?.Invoke(true);
    }

    private void EndFever()
    {
        IsFever = false;
        SetGauge(0);
        if (gm != null)
        {
            gm.FeverSpeedMultiplier = 1f;
            gm.SetInvincible(postInvincibleTime);
        }
        IsPostFever = postInvincibleTime > 0f;
        postTimer = postInvincibleTime;
        OnFeverChanged?.Invoke(false);
    }

    private void StopAll()
    {
        bool wasFever = IsFever;
        IsFever = false;
        IsPostFever = false;
        decayTimer = feverTimer = postTimer = 0f;
        if (gm != null) gm.FeverSpeedMultiplier = 1f;
        ApplyBodyColor(Color.white);
        if (wasFever) OnFeverChanged?.Invoke(false);
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing) return;
        float dt = Time.deltaTime;

#if UNITY_EDITOR || DEBUG
        // [디버그] F6: 게이지 1칸 충전 (Near Miss 와 동일)
        if (Input.GetKeyDown(KeyCode.F6)) HandleNearMiss(0);
#endif

        if (IsFever)
        {
            feverTimer -= dt;
            OnGaugeChanged?.Invoke(Gauge, maxGauge); // UI 가 남은 시간을 그리도록

            Color c = Color.HSVToRGB(Mathf.Repeat(Time.time * rainbowSpeed, 1f), 0.75f, 1f);
            // 끝나기 직전: 점점 빠르게 깜빡임
            if (feverTimer < endWarningTime)
            {
                float t = 1f - Mathf.Clamp01(feverTimer / Mathf.Max(0.01f, endWarningTime));
                float freq = Mathf.Lerp(2f, 10f, t);
                c.a = Mathf.Lerp(1f, 0.25f, 0.5f + 0.5f * Mathf.Sin(Time.time * freq * Mathf.PI * 2f));
            }
            ApplyBodyColor(c);

            if (feverTimer <= 0f) EndFever();
        }
        else if (IsPostFever)
        {
            postTimer -= dt;
            Color c = Color.white;
            c.a = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? 0.25f : 1f; // 깜빡임
            ApplyBodyColor(c);
            if (postTimer <= 0f)
            {
                IsPostFever = false;
                ApplyBodyColor(Color.white);
            }
        }
        else if (Gauge > 0)
        {
            decayTimer += dt;
            if (decayTimer >= decayInterval)
            {
                decayTimer = 0f;
                SetGauge(Gauge - 1);
            }
        }
    }

    private void ApplyBodyColor(Color c)
    {
        if (body == null)
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player != null) body = player.GetComponent<SpriteRenderer>();
        }
        if (body != null) body.color = c;
    }

    /// <summary>Fever 중 장애물과 닿았을 때: 그 장애물을 부숨 (PlayerController 에서 호출)</summary>
    public void BreakObstacle(Collider2D hit, Vector3 from)
    {
        if (hit == null) return;
        var obstacle = hit.GetComponentInParent<Obstacle>();
        GameObject root = obstacle != null ? obstacle.gameObject : hit.gameObject;
        if (root == null || !root.activeInHierarchy) return;

        float scroll = gm != null ? gm.CurrentScrollSpeed : 0f;
        ObstacleShatter.Shatter(root, from, shatterGrid, shatterSpeed, shatterLifetime, scroll);
        root.SetActive(false);
        Destroy(root);

        if (gm != null && shardsPerBreak > 0) gm.CollectShard(shardsPerBreak);

        if (cam != null) cam.Shake(shakeIntensity, shakeDuration);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayShieldBreak();
    }
}
