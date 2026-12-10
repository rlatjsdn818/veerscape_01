using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

/// <summary>
/// 플레이어 캐릭터 제어:
/// - 평상시: 바닥 또는 천장에서 농구공/바운스볼처럼 통통 바운스
/// - 클릭 시: 중력 반전 (바닥 중력 <-> 천장 중력)으로 궤도를 틀어 반대편으로 이동
/// - 전방 부스트 시 수직 물리 속도와 시간을 비례 동기화하여 궤적 꺾임(Kink) 방지
/// - 스프라이트 및 히트박스(콜라이더) 크기 제어
/// - 장애물 충돌 시 사망
/// </summary>
public class PlayerController : MonoBehaviour
{
    [Header("Movement & Speed Settings")]
    [Tooltip("전체 수직 속도/템포 배율. 값이 클수록 이동과 바운스가 빨라집니다.")]
    [Range(0.5f, 3f)]
    public float speedMultiplier = 1.6f;

    [Tooltip("바운스 높이 (바닥/천장에서 튀어오르는 높이)")]
    public float bounceHeight = 2.0f;

    [Tooltip("중력 가속도 기본값 (난이도 및 속도 배율과 곱해짐)")]
    public float baseGravity = 45f;

    [Header("Boundaries")]
    public float topBound = 4.2f;
    public float bottomBound = -4.2f;

    [Header("Physics Sync Options")]
    [Tooltip("전방 속도(부스트)에 비례해 수직 바운스/낙하 시간까지 가속시킬지 여부. 기본값 false(권장): 위아래 조작 리듬이 항상 일정하게 유지되어 완벽히 예측 가능한 컨트롤이 가능해집니다.")]
    public bool syncVerticalWithForwardSpeed = false;

    [Header("Visual & Hitbox (Size)")]
    [Tooltip("플레이어 스프라이트의 기본 크기. 0.35~0.4 권장 (기존 0.6에서 축소)")]
    public Vector3 normalScale = Vector3.one * 0.38f;

    [Tooltip("히트박스(콜라이더) 크기 배율. 1.0이면 기본, 0.8이면 살짝 빗겨맞아도 살려주는 너그러운 판정.")]
    [Range(0.3f, 1.5f)]
    public float hitboxScale = 0.85f;

    [Header("Trajectory Facing")]
    [Tooltip("이동 궤도(진행 방향)에 맞춰 공이 그 각도만큼 기울어지도록 회전")]
    public bool faceTrajectory = true;
    [Tooltip("회전 추종 속도. 클수록 궤도 각도에 즉각적으로 붙습니다.")]
    public float faceRotationSpeed = 18f;
    [Tooltip("최대 기울기 각도 (도)")]
    [Range(0f, 90f)]
    public float maxFaceAngle = 70f;

    [Header("Entrance Settings")]
    [Tooltip("게임 시작 시 화면 밖 등장 연출 사용 여부")]
    public bool enableEntranceAnimation = true;
    [Tooltip("게임 시작 시 플레이어가 등장하는 화면 밖 시작 X 좌표")]
    public float offscreenStartX = -12f;
    [Tooltip("등장 완료 후 게임이 진행되는 기준 플레이어 X 좌표")]
    public float playPositionX = -6f;
    [Tooltip("화면 밖에서 기준 위치까지 이동하는 시간(초)")]
    public float entranceDuration = 0.8f;

    private bool isEntering = false;
    private float entranceTimer = 0f;

    public bool IsEntering => isEntering;

    // 현재 수직 속도
    private float verticalVelocity = 0f;

    // 중력 방향: -1 = 바닥(아래) 중력, 1 = 천장(위) 중력
    // 바닥/천장에 닿아도 바뀌지 않으며, 플레이어가 클릭할 때만 반전됩니다.
    private int gravityDirection = -1;

    [Header("Death Shatter")]
    [Tooltip("사망 시 공을 몇 x 몇 조각으로 깨뜨릴지")]
    [Min(1)] public int deathShatterGrid = 4;
    [Tooltip("파편이 튀어나가는 속도")]
    public float deathShatterSpeed = 6f;
    [Tooltip("파편이 사라지기까지의 시간(초)")]
    public float deathShatterLifetime = 0.9f;

    private bool isDead = false;
    private GameManager gm;
    private float playStartTime;
    private SpriteRenderer[] spriteRenderers;
    private PlayerShield shield;

    void Awake()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        shield = GetComponent<PlayerShield>();
    }

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart += HandleGameStart;
            gm.OnGameOver += HandleGameOver;
        }

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        ApplyHitboxSize();
        SetSpriteVisibility(true);
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnGameOver -= HandleGameOver;
        }
    }

    /// <summary>
    /// 인스펙터의 hitboxScale 값에 맞추어 콜라이더 크기를 갱신합니다.
    /// </summary>
    public void ApplyHitboxSize()
    {
        var col = GetComponent<Collider2D>();
        if (col is BoxCollider2D boxCol)
        {
            boxCol.size = new Vector2(hitboxScale, hitboxScale);
        }
        else if (col is CircleCollider2D circleCol)
        {
            circleCol.radius = 0.5f * hitboxScale;
        }
    }

    void HandleGameStart()
    {
        isDead = false;
        transform.localScale = normalScale;
        transform.rotation = Quaternion.identity;
        gravityDirection = -1; // 시작 시 아래(바닥) 중력
        verticalVelocity = 0f;
        ApplyHitboxSize();
        SetSpriteVisibility(true);

        if (enableEntranceAnimation)
        {
            isEntering = true;
            if (gm != null) gm.SetPlayerEntering(true);
            entranceTimer = 0f;
            transform.position = new Vector3(offscreenStartX, 0f, 0f);

            var trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.Clear();
        }
        else
        {
            isEntering = false;
            if (gm != null) gm.SetPlayerEntering(false);
            transform.position = new Vector3(playPositionX, 0f, 0f);
            playStartTime = Time.time;
        }
    }

    void HandleGameOver()
    {
        isDead = true;
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing || isDead) return;
        if (gm.IsPaused) return; // 일시정지 중에는 입력/이동 무시

        // 0. 화면 밖 등장 연출 처리
        if (isEntering)
        {
            entranceTimer += Time.deltaTime;
            float t = Mathf.Clamp01(entranceTimer / Mathf.Max(0.01f, entranceDuration));
            // Ease-Out Sine: 화면 밖에서 속도감 있게 등장하여 playPositionX 위치로 부드럽게 감속 정착
            float smoothT = Mathf.Sin(t * Mathf.PI * 0.5f);
            float currentX = Mathf.Lerp(offscreenStartX, playPositionX, smoothT);
            transform.position = new Vector3(currentX, 0f, 0f);

            if (t >= 1f)
            {
                isEntering = false;
                transform.position = new Vector3(playPositionX, 0f, 0f);
                playStartTime = Time.time;
                verticalVelocity = 0f;
                if (gm != null) gm.ResetDistance();
            }
            return; // 등장 중에는 수직 바운스 및 조작 입력 무시
        }

        // 1. 등록된 키(좌클릭, 스페이스바 등)로 중력 반전 (궤도 전환)
        // 시작 직후 0.1초 및 UI 터치는 무시
        bool inputTriggered = false;
        if (KeybindManager.Instance != null)
        {
            inputTriggered = KeybindManager.Instance.IsActionTriggered();
        }
        else
        {
            inputTriggered = (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        }

        if (inputTriggered && Time.time - playStartTime > 0.1f)
        {
            // 중력 방향 반전 (-1 <-> 1)
            gravityDirection *= -1;

            // 클릭 시 반전된 중력 방향으로 즉각적인 추진력을 부여해 반응성을 높임
            var tierData = DifficultyConfig.GetTier(gm.Distance);
            float baseSpeed = tierData.verticalSpeed * speedMultiplier;
            verticalVelocity = gravityDirection * Mathf.Max(Mathf.Abs(verticalVelocity), baseSpeed * 1.2f);

            if (SFXManager.Instance != null) SFXManager.Instance.PlayClick();
            if (VFXManager.Instance != null) VFXManager.Instance.SpawnClickEffect(transform.position);
        }

        // 2. 난이도 및 배율 기반 물리 파라미터 계산
        var tier = DifficultyConfig.GetTier(gm.Distance);
        float baseScrollSpeed = tier.scrollSpeed * gm.scrollSpeedMultiplier;






        // 수직 물리 시간: 기본값(권장)은 Time.deltaTime으로 일정하게 유지하여
        // 전방 속도가 빨라져도 위아래 점프/바운스 리듬과 근육 기억이 100% 동일하게 유지됩니다.
        float effectiveDeltaTime = Time.deltaTime;
        if (syncVerticalWithForwardSpeed && baseScrollSpeed > 0.001f)
        {
            float boostRatio = Mathf.Max(1f, gm.CurrentScrollSpeed / baseScrollSpeed);
            effectiveDeltaTime *= boostRatio;
        }

        float currentSpeedScale = (tier.verticalSpeed / 4f) * speedMultiplier;
        float gravity = baseGravity * currentSpeedScale;
        float bounceSpeed = Mathf.Sqrt(2f * gravity * bounceHeight);

        // 3. 중력 가속도 적용 (부스트 동기화 시간 기준)
        verticalVelocity += gravityDirection * gravity * effectiveDeltaTime;

        // 최대 낙하 속도 제한 (터미널 벨로시티)
        float maxSpeed = bounceSpeed * 1.5f;
        verticalVelocity = Mathf.Clamp(verticalVelocity, -maxSpeed, maxSpeed);

        // 4. X축 전진 이동
        float newX = transform.position.x + gm.CurrentScrollSpeed * Time.deltaTime;

        // 5. Y축 이동 및 천장/바닥 바운스 (부스트 동기화 시간 기준)
        float newY = transform.position.y + verticalVelocity * effectiveDeltaTime;

        // 천장 충돌 체크
        if (newY >= topBound)
        {
            newY = topBound;
            // 위로 향하던 속도를 아래로 반사 (중력 방향은 유지)
            verticalVelocity = -bounceSpeed;
            OnBounce(new Vector3(newX, topBound, 0f));
        }
        // 바닥 충돌 체크
        else if (newY <= bottomBound)
        {
            newY = bottomBound;
            // 아래로 떨어지던 속도를 위로 반사 (중력 방향은 유지)
            verticalVelocity = bounceSpeed;
            OnBounce(new Vector3(newX, bottomBound, 0f));
        }

        transform.position = new Vector3(newX, newY, 0f);

        // 6. 궤도 방향으로 회전 (전진 속도 vs 수직 속도의 각도)
        UpdateFacing(gm.CurrentScrollSpeed, verticalVelocity * (effectiveDeltaTime / Mathf.Max(Time.deltaTime, 0.0001f)));
    }

    void UpdateFacing(float vx, float vy)
    {
        if (!faceTrajectory) return;
        float target = Mathf.Atan2(vy, Mathf.Max(vx, 0.01f)) * Mathf.Rad2Deg;
        target = Mathf.Clamp(target, -maxFaceAngle, maxFaceAngle);
        float current = transform.eulerAngles.z;
        float z = Mathf.LerpAngle(current, target, 1f - Mathf.Exp(-faceRotationSpeed * Time.deltaTime));
        transform.rotation = Quaternion.Euler(0f, 0f, z);
    }

    void OnBounce(Vector3 bouncePos)
    {
        if (VFXManager.Instance != null) VFXManager.Instance.SpawnBounceEffect(bouncePos);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayBounce();

        StopAllCoroutines();
        StartCoroutine(SquashAnimation());
    }

    IEnumerator SquashAnimation()
    {
        float duration = 0.08f;
        float elapsed = 0f;
        // 찌그러지는 비율 (Y축 축소, X축 확대)
        Vector3 squashed = new Vector3(normalScale.x * 1.3f, normalScale.y * 0.7f, normalScale.z);

        while (elapsed < duration)
        {
            transform.localScale = Vector3.Lerp(squashed, normalScale, elapsed / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.localScale = normalScale;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead || isEntering || gm == null) return;

        // 사망 영역 (ObstacleKillZone) 충돌 체크: 킬존 접촉 시 즉시 사망
        var killZone = other.GetComponent<ObstacleKillZone>();

        // Fever 중: 닿는 장애물을 모두 부수며 통과
        var fever = FeverSystem.Instance;
        if (killZone != null && fever != null && fever.IsFever)
        {
            fever.BreakObstacle(other, transform.position);
            return;
        }

        if (killZone != null && !gm.IsInvincible)
        {
            // 쉴드가 있으면 죽지 않고 장애물을 깨뜨림
            if (shield != null && shield.TryAbsorb(other)) return;
            Die();
        }
    }

    void OnTriggerStay2D(Collider2D other)
    {
        OnTriggerEnter2D(other);
    }

    [Header("Gore Death")]
    [Tooltip("이 단계들에서 죽으면 피가 터지는 사망 연출")]
    public string[] goreDeathZones = { "REALIZATION", "UTOPIA" };

    private bool IsGoreZone()
    {
        if (gm == null || goreDeathZones == null || !DifficultyConfig.HasProfile) return false;
        string zone = DifficultyConfig.GetTier(gm.Distance).zoneName;
        foreach (var z in goreDeathZones)
            if (string.Equals(z, zone, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    void Die()
    {
        if (isDead || isEntering) return;
        isDead = true;
        if (IsGoreZone())
        {
            // 후반 단계: 피가 공격적으로 터지는 사망 + 전용 소리
            if (VFXManager.Instance != null) VFXManager.Instance.SpawnGoreDeath(transform.position);
            if (SFXManager.Instance != null) SFXManager.Instance.PlayGoreDeath();
        }
        else if (VFXManager.Instance != null) VFXManager.Instance.SpawnDeathEffect(transform.position);

        // 공 본체를 조각내서 흩뿌림 (화면 스크롤은 멈추므로 scrollSpeed 0)
        var body = GetComponent<SpriteRenderer>();
        if (body != null && body.enabled)
            ObstacleShatter.ShatterRenderer(body, transform.position, deathShatterGrid, deathShatterSpeed, deathShatterLifetime, 0f);

        SetSpriteVisibility(false);
        gm.EndGame();
    }

    /// <summary>
    /// 플레이어 본체의 스프라이트만 투명/비활성화합니다.
    /// (파티클 시스템이나 자식 이펙트는 건드리지 않아 사망 시에도 파티클이 끊김 없이 정상 출력됩니다)
    /// </summary>
    public void SetSpriteVisibility(bool visible)
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0)
        {
            spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        foreach (var sr in spriteRenderers)
        {
            if (sr != null)
            {
                sr.enabled = visible;
            }
        }
    }

    /// <summary>게임 리트라이 시 비주얼 및 상태 리셋</summary>
    public void ResetVisual()
    {
        isEntering = false;
        transform.position = new Vector3(playPositionX, 0f, 0f);
        transform.localScale = normalScale;
        transform.rotation = Quaternion.identity;
        isDead = false;
        gravityDirection = -1;
        verticalVelocity = 0f;

        ApplyHitboxSize();
        SetSpriteVisibility(true);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 에디터에서 수치를 조절할 때 실시간 반영
        if (!Application.isPlaying)
        {
            transform.localScale = normalScale;
            ApplyHitboxSize();
        }
    }
#endif
}
