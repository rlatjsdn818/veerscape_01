using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 에디터 프리팹 및 인스펙터 설정 기반 장애물 스포너:
/// 1. 바닥/천장 큰 가시 (Big Spike): 바닥과 천장에 든든하게 고정되어 경로를 차단하는 대형 가시
/// 2. 공중 작은 회전 가시 (Small Spinning Spike): 공중에 떠서 훨씬 작은 크기(0.5~0.7)로 빙글빙글 회전하는 가시
/// 3. 공중 회전 톱니바퀴 (Spinning Saw): 원형으로 맹렬하게 회전하는 톱날 장애물
/// </summary>
public class ObstacleSpawner : MonoBehaviour
{
    [Tooltip("기본 가시(Spike) 장애물 프리팹 (공중 작은 회전 가시 등)")]
    [SerializeField] private GameObject obstaclePrefab;

    [Tooltip("바닥/천장 큰 가시(Big Spike) 전용 프리팹 (미할당 시 자동 탐색)")]
    [SerializeField] private GameObject bigSpikePrefab;

    [Tooltip("회전 톱니바퀴(Saw) 장애물 프리팹 (미할당 시 자동 탐색)")]
    [SerializeField] private GameObject sawPrefab;

    [Tooltip("공중 작은 회전 가시 전용 프리팹 (기존 빨간 삼각 가시, 미할당 시 자동 탐색)")]
    [SerializeField] private GameObject spinningSpikePrefab;

    [Tooltip("톱니바퀴 가운데에 플레이어를 쳐다보는 눈을 붙일 단계 이름")]
    [SerializeField] private string[] sawEyeZones = { "UTOPIA" };

    [Tooltip("장애물 가장자리와 가장자리 사이의 최소 빈 공간 (월드 단위). 패턴끼리, 그리고 한 패턴 안의 톱니/작은 가시끼리 다닥다닥 붙어 길이 막히지 않도록 보장")]
    [SerializeField] private float minClearGap = 2.6f;

    [Tooltip("날아오는 가시가 지나가지 않는 가운데 구역의 반높이 (월드 단위). 플레이어가 가운데에 있으면 가까운 위/아래 바깥쪽으로 날아옴")]
    [SerializeField] private float flyingSpikeCenterGap = 1.4f;

    [Header("Zone Transition (단계 전환 구간)")]
    [Tooltip("단계가 바뀌기 전 몇 초 동안은 장애물이 플레이어에게 도착하지 않게 비움")]
    [SerializeField] private float transitionClearBefore = 1.5f;
    [Tooltip("단계가 바뀐 뒤 몇 초 동안은 장애물이 플레이어에게 도착하지 않게 비움")]
    [SerializeField] private float transitionClearAfter = 1.5f;

    private GameManager gm;
    private float spawnTimer;
    private bool flyingBlocked; // 이번 스폰에서 날아오는 가시 금지 (전환 구간에 날아들 수 있어서)

    // 직전 패턴의 가장 오른쪽 가장자리 (장애물 폭 포함). 다음 패턴의 왼쪽 가장자리는 여기서 minClearGap 이상 떨어짐
    private float lastRightEdge = float.MinValue;

    // 이번 패턴에서 생성한 장애물 (중심 X 기준 반폭) → 패턴 전체를 겹치지 않게 밀어냄
    private struct Placed { public Transform t; public float halfWidth; }
    private readonly List<Placed> pending = new List<Placed>();

    // 장애물 반폭 (Near Miss 영역 기준, 월드 단위, 크기 1일 때)
    private const float SAW_HALF_WIDTH = 1.35f;
    private const float SMALL_SPIKE_HALF_WIDTH = 0.8f;
    private const float BIG_SPIKE_HALF_WIDTH = 0.65f;

    private float CameraSpawnX => Camera.main != null ? Camera.main.transform.position.x + 20f : 15f;

    /// <summary>패턴 시작 X (화면 앞 스폰 지점). 직전 패턴과 겹치면 스폰 후 뒤로 밀어냄</summary>
    private float SPAWN_X => CameraSpawnX;
    private const float TOP_BOUND = 4.2f;
    private const float BOTTOM_BOUND = -4.2f;

    private static readonly Dictionary<string, Color> zoneColors = new Dictionary<string, Color>
    {
        { "INTRODUCTION", new Color(0.95f, 0.25f, 0.25f) },
        { "SERENITY",     new Color(0.9f, 0.2f, 0.6f) },
        { "TENSION",      new Color(0.8f, 0.2f, 0.75f) },
        { "FRACTURE",     new Color(0.6f, 0.2f, 0.9f) },
        { "INVERSION",    new Color(0.15f, 0.75f, 0.7f) },
        { "DISTORTION",   new Color(0.95f, 0.45f, 0.1f) },
        { "REALIZATION",  new Color(0.85f, 0.2f, 0.2f) },
        { "UTOPIA",       new Color(1.0f, 0.1f, 0.1f) }
    };

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart += ResetSpawner;
        }

        // bigSpikePrefab 미할당 시 자동 로드
        if (bigSpikePrefab == null)
        {
#if UNITY_EDITOR
            bigSpikePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BigSpikePrefab.prefab");
#endif
            if (bigSpikePrefab == null) bigSpikePrefab = obstaclePrefab;
        }

        // sawPrefab이 인스펙터에서 미할당된 경우 자동으로 Prefabs 탐색
        if (sawPrefab == null)
        {
#if UNITY_EDITOR
            sawPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SawPrefab.prefab");
#endif
        }

        // spinningSpikePrefab 미할당 시 자동 로드
        if (spinningSpikePrefab == null)
        {
#if UNITY_EDITOR
            spinningSpikePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SpinningSpikePrefab.prefab");
#endif
        }
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= ResetSpawner;
        }
    }

    void ResetSpawner()
    {
        spawnTimer = 2.0f;
        lastRightEdge = float.MinValue;
        pending.Clear();
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing || gm.IsPlayerEntering) return;

#if UNITY_EDITOR || DEBUG
        // [디버그] F8: 날아오는 가시 즉시 생성
        if (Input.GetKeyDown(KeyCode.F8)) SpawnFlyingSpike(DifficultyConfig.GetTier(gm.Distance));
        // [디버그] F7: 톱니바퀴 즉시 생성
        if (Input.GetKeyDown(KeyCode.F7)) { SpawnSawBlade(DifficultyConfig.GetTier(gm.Distance)); pending.Clear(); }
#endif

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            // 직전 패턴이 아직 스폰 지점 앞을 차지하고 있으면 잠깐 대기 (겹쳐 놓아서 길이 막히는 것 방지)
            if (lastRightEdge + minClearGap > CameraSpawnX + 0.5f)
            {
                spawnTimer = 0.05f;
                return;
            }

            // 단계 전환 구간: 이 장애물이 플레이어에게 도착할 지점이 전환 구간에 걸리면 생성하지 않음
            float now = gm.Distance;
            float ahead = SpawnAheadOfPlayer();
            if (OverlapsTransition(now + ahead, now + ahead + 10f))
            {
                spawnTimer = 0.1f;
                return;
            }
            // 날아오는 가시는 정지 장애물보다 훨씬 빨리 도착하므로, 지금부터 도착 지점까지 전환 구간이 끼어 있으면 금지
            flyingBlocked = OverlapsTransition(now, now + ahead + 10f);

            pending.Clear();
            float extraDistance = SpawnPattern();
            CommitPattern();
            var tier = DifficultyConfig.GetTier(gm.Distance);

            float speed = Mathf.Max(gm.CurrentScrollSpeed, 1f);
            // 복합 패턴 후의 딜레이를 0.55배로 축소하여 빈 구간 없이 긴장감 유지
            spawnTimer = Random.Range(tier.spawnIntervalMin, tier.spawnIntervalMax) + (extraDistance / speed * 0.55f);
        }
    }

    /// <summary>스폰 지점이 플레이어보다 몇 m(유닛) 앞인지</summary>
    private float SpawnAheadOfPlayer()
    {
        if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
        float px = cachedPlayer != null ? cachedPlayer.transform.position.x
                 : (Camera.main != null ? Camera.main.transform.position.x : 0f);
        return Mathf.Max(0f, CameraSpawnX - px);
    }

    /// <summary>
    /// [from, to] (m) 가 어떤 단계 경계의 "비워둘 구간"과 겹치는지.
    /// 비워둘 구간 = 경계 - (앞 단계 속도 × transitionClearBefore) ~ 경계 + (새 단계 속도 × transitionClearAfter)
    /// </summary>
    private bool OverlapsTransition(float from, float to)
    {
        for (int i = 1; i < DifficultyConfig.TierCount; i++)
        {
            var prev = DifficultyConfig.GetTierAt(i - 1);
            var next = DifficultyConfig.GetTierAt(i);
            float z = next.minDistance;
            float lo = z - transitionClearBefore * Mathf.Max(1f, prev.scrollSpeed * gm.scrollSpeedMultiplier);
            float hi = z + transitionClearAfter * Mathf.Max(1f, next.scrollSpeed * gm.scrollSpeedMultiplier);
            if (to > lo && from < hi) return true;
        }
        return false;
    }

    /// <summary>
    /// 이번 패턴의 왼쪽 가장자리가 직전 패턴의 오른쪽 가장자리에서 minClearGap 이상 떨어지도록
    /// 패턴 전체를 오른쪽으로 밀고, 이번 패턴의 오른쪽 가장자리를 기록.
    /// (날아오는 가시는 움직이므로 등록하지 않아 자리를 차지하지 않음)
    /// </summary>
    void CommitPattern()
    {
        if (pending.Count == 0) return;

        float left = float.MaxValue, right = float.MinValue;
        foreach (var p in pending)
        {
            if (p.t == null) continue;
            float x = p.t.position.x;
            left = Mathf.Min(left, x - p.halfWidth);
            right = Mathf.Max(right, x + p.halfWidth);
        }
        if (left == float.MaxValue) { pending.Clear(); return; }

        float shift = lastRightEdge + minClearGap - left;
        if (shift > 0f)
        {
            foreach (var p in pending)
                if (p.t != null) p.t.position += new Vector3(shift, 0f, 0f);
            right += shift;
        }
        lastRightEdge = right;
        pending.Clear();
    }

    void Register(GameObject root, float halfWidth)
    {
        if (root != null) pending.Add(new Placed { t = root.transform, halfWidth = halfWidth });
    }

    float SpawnPattern()
    {
        var tier = DifficultyConfig.GetTier(gm.Distance);

        // 패턴 목록 (위아래 가시를 같은 자리에 마주 세우는 "복도/게이트" 배치는 쓰지 않음):
        // 0: 바닥/천장 큰 가시 (단일, 가끔 반대쪽에 하나 더)
        // 3: 지그재그 대형 가시 (위/아래 번갈아 4~6개)
        // 4: 공중 작은 회전 가시
        // 5: 공중 회전 톱니바퀴
        // 6: 전방에서 날아오는 가시 (경고 표시 후 발사)
        List<int> patterns = new List<int> { 0, 3, 4, 5, 6 };
        if (tier.zigzag) patterns.Add(3);   // 뒤 단계일수록 지그재그 비중 증가
        if (tier.randomMix) patterns.Add(patterns[Random.Range(0, patterns.Count)]);

        if (flyingBlocked) patterns.RemoveAll(p => p == 6);
        int pick = patterns[Random.Range(0, patterns.Count)];

        switch (pick)
        {
            case 0: return SpawnSingleBigSpike(tier);
            case 3: return SpawnZigzag(tier);
            case 4: return SpawnSmallSpinningSpike(tier);
            case 5: return SpawnSawBlade(tier);
            case 6: return SpawnFlyingSpike(tier);
        }
        return 0f;
    }

    private GameObject BigSpikePrefabToUse => bigSpikePrefab != null ? bigSpikePrefab : obstaclePrefab;
    private GameObject SpinningSpikePrefabToUse => spinningSpikePrefab != null ? spinningSpikePrefab : obstaclePrefab;

    /// <summary>
    /// [타입 1] 바닥/천장 큰 가시: 35% 확률로 2연속 스폰하여 밀도 증가
    /// </summary>
    float SpawnSingleBigSpike(DifficultyConfig.TierData tier)
    {
        bool isTop = Random.value > 0.5f;
        float h = Random.Range(tier.obstacleHeightMin, tier.obstacleHeightMax);
        float scaleX = h * 0.75f;
        float scaleY = h;
        float y = isTop ? TOP_BOUND - (scaleY * 0.5f) : BOTTOM_BOUND + (scaleY * 0.5f);
        Quaternion rot = isTop ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;

        CreateBigSpike(BigSpikePrefabToUse, new Vector3(SPAWN_X, y, 0f), new Vector3(scaleX, scaleY, 1.0f), rot, tier.zoneName);

        // 35% 확률로 바로 뒤에 반대쪽 또는 같은 쪽에 추가 가시 배치
        if (Random.value < 0.35f)
        {
            bool secondTop = !isTop; // 두 번째는 항상 반대쪽 (지그재그)
            float h2 = Random.Range(tier.obstacleHeightMin, tier.obstacleHeightMax);
            float sY2 = h2;
            float sX2 = sY2 * 0.75f;
            float y2 = secondTop ? TOP_BOUND - (sY2 * 0.5f) : BOTTOM_BOUND + (sY2 * 0.5f);
            Quaternion rot2 = secondTop ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;

            CreateBigSpike(BigSpikePrefabToUse, new Vector3(SPAWN_X + 2.2f, y2, 0f), new Vector3(sX2, sY2, 1.0f), rot2, tier.zoneName);
            return 2.2f;
        }

        return 0f;
    }

    /// <summary>
    /// 지그재그 대형 가시 패턴: 4~6개 연속 지그재그
    /// </summary>
    float SpawnZigzag(DifficultyConfig.TierData tier)
    {
        int count = Random.Range(4, 7);
        bool isTop = Random.value > 0.5f;

        for (int i = 0; i < count; i++)
        {
            float x = SPAWN_X + i * 2.4f;
            float h = Random.Range(tier.obstacleHeightMin, tier.obstacleHeightMax);
            float sY = h;
            float sX = sY * 0.75f;
            float y = isTop ? TOP_BOUND - (sY * 0.5f) : BOTTOM_BOUND + (sY * 0.5f);
            Quaternion rot = isTop ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;

            CreateBigSpike(BigSpikePrefabToUse, new Vector3(x, y, 0f), new Vector3(sX, sY, 1.0f), rot, tier.zoneName);
            isTop = !isTop;
        }
        return (count - 1) * 2.4f;
    }

    /// <summary>
    /// [타입 2] 공중 작은 회전 가시: 40% 확률로 2연속 출현
    /// </summary>
    float SpawnSmallSpinningSpike(DifficultyConfig.TierData tier)
    {
        // 바닥/천장 큰 가시(기둥형)와 분리: 기존 빨간 삼각 가시 + 삼각 히트박스 프리팹 사용
        GameObject targetPrefab = SpinningSpikePrefabToUse;
        if (targetPrefab == null) return 0f;

        float[] yPositions = new float[] { 0f, 1.3f, -1.3f, 2.0f, -2.0f };
        float targetY = yPositions[Random.Range(0, yPositions.Length)];
        float smallSize = Random.Range(0.5f, 0.68f);

        SpawnSingleSmallSpike(targetPrefab, SPAWN_X, targetY, smallSize, tier.zoneName);

        // 40% 확률로 2연속 스폰
        if (Random.value < 0.40f)
        {
            float targetY2 = yPositions[Random.Range(0, yPositions.Length)];
            // 가장자리 사이에 minClearGap 만큼 빈 공간
            float offset = SMALL_SPIKE_HALF_WIDTH * smallSize * 2f + minClearGap;
            SpawnSingleSmallSpike(targetPrefab, SPAWN_X + offset, targetY2, smallSize, tier.zoneName);
            return offset;
        }

        return 0f;
    }

    void SpawnSingleSmallSpike(GameObject targetPrefab, float x, float y, float size, string zoneName)
    {
        GameObject root = Instantiate(targetPrefab, new Vector3(x, y, 0f), Quaternion.identity);
        root.transform.localScale = new Vector3(size, size, 1.0f);
        Register(root, SMALL_SPIKE_HALF_WIDTH * size);

        var obs = root.GetComponent<Obstacle>();
        if (obs != null)
        {
            obs.rotateSpeed = (Random.value > 0.5f ? 1 : -1) * Random.Range(200f, 320f);
            if (Random.value < 0.35f)
            {
                obs.isMoving = true;
                obs.movingAmplitude = Random.Range(0.4f, 0.8f);
                obs.movingFrequency = Random.Range(2f, 3.5f);
            }
        }
        ApplyColor(root, zoneName);
    }

    private PlayerController cachedPlayer;

    /// <summary>
    /// [타입 4] 전방에서 날아오는 가시: 플레이어의 현재 높이를 겨냥해 경고(! + 선)를 띄운 뒤 그 선을 따라 날아옴.
    /// 빠른 단계일수록 경고 시간이 짧아짐.
    /// </summary>
    float SpawnFlyingSpike(DifficultyConfig.TierData tier)
    {
        GameObject prefab = SpinningSpikePrefabToUse;
        if (prefab == null) return 0f;

        if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
        float y = cachedPlayer != null ? cachedPlayer.transform.position.y : Random.Range(-2f, 2f);
        // 가운데(지그재그 주 동선)는 비워둠: 가운데 구역 안이면 가까운 위/아래 바깥으로 밀어냄
        if (Mathf.Abs(y) < flyingSpikeCenterGap)
        {
            float side = Mathf.Abs(y) < 0.05f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(y);
            y = side * flyingSpikeCenterGap;
        }
        y = Mathf.Clamp(y, BOTTOM_BOUND + 0.6f, TOP_BOUND - 0.6f);

        // 삼각 가시(끝이 위)를 90도 돌려 끝이 왼쪽(플레이어 쪽)을 향하게, 진행 방향으로 길쭉하게
        GameObject root = Instantiate(prefab, new Vector3(SPAWN_X, y, 0f), Quaternion.Euler(0f, 0f, 90f));
        root.transform.localScale = new Vector3(0.5f, 0.8f, 1f);

        var obs = root.GetComponent<Obstacle>();
        if (obs != null)
        {
            obs.rotateSpeed = 0f;
            obs.isMoving = false;
        }
        ApplyColor(root, tier.zoneName);

        float warning = Mathf.Clamp(6f / Mathf.Max(0.1f, tier.scrollSpeed), 0.6f, 1.2f);
        root.AddComponent<FlyingSpike>().Init(y, warning, 10f);
        return 0f;
    }

    /// <summary>
    /// [타입 3] 공중 회전 톱니바퀴 (Spinning Saw Blade): 45% 확률로 2단 톱니 출현
    /// </summary>
    float SpawnSawBlade(DifficultyConfig.TierData tier)
    {
        GameObject targetPrefab = sawPrefab != null ? sawPrefab : obstaclePrefab;
        if (targetPrefab == null) return 0f;

        float[] yPositions = new float[] { 0f, 1.4f, -1.4f, 2.2f, -2.2f };
        float targetY = yPositions[Random.Range(0, yPositions.Length)];
        float sawSize = Random.Range(0.7f, 1.05f);

        SpawnSingleSaw(targetPrefab, SPAWN_X, targetY, sawSize, tier.zoneName);

        // 45% 확률로 2연속 톱니 또는 상/하 톱니 배치
        if (Random.value < 0.45f)
        {
            float targetY2 = yPositions[Random.Range(0, yPositions.Length)];
            // 톱니끼리 다닥다닥 붙지 않게: 가장자리 사이에 minClearGap 만큼 빈 공간
            float offset = SAW_HALF_WIDTH * sawSize * 2f + minClearGap;
            SpawnSingleSaw(targetPrefab, SPAWN_X + offset, targetY2, sawSize, tier.zoneName);
            return offset;
        }

        return 0f;
    }

    void SpawnSingleSaw(GameObject targetPrefab, float x, float y, float size, string zoneName)
    {
        GameObject root = Instantiate(targetPrefab, new Vector3(x, y, 0f), Quaternion.identity);
        root.transform.localScale = new Vector3(size, size, 1.0f);
        Register(root, SAW_HALF_WIDTH * size);

        var obs = root.GetComponent<Obstacle>();
        if (obs != null)
        {
            obs.rotateSpeed = (Random.value > 0.5f ? 1 : -1) * Random.Range(220f, 360f);
            if (Random.value < 0.4f)
            {
                obs.isMoving = true;
                obs.movingAmplitude = Random.Range(0.5f, 1.0f);
                obs.movingFrequency = Random.Range(1.8f, 3f);
            }
        }
        ApplyColor(root, zoneName);

        if (sawEyeZones != null && System.Array.Exists(sawEyeZones,
                z => string.Equals(z, zoneName, System.StringComparison.OrdinalIgnoreCase)))
            root.AddComponent<SawEye>();
    }

    /// <summary>
    /// 대형 가시 전용 생성 메서드 (바닥/천장 고정, 회전하지 않음)
    /// </summary>
    void CreateBigSpike(GameObject prefab, Vector3 position, Vector3 scale, Quaternion rotation, string zoneName)
    {
        if (prefab == null) return;

        GameObject root = Instantiate(prefab, position, rotation);
        root.transform.localScale = scale;
        Register(root, BIG_SPIKE_HALF_WIDTH);

        var obs = root.GetComponent<Obstacle>();
        if (obs != null)
        {
            // 바닥/천장의 큰 가시는 돌지 않고 바닥에 고정
            obs.rotateSpeed = 0f;
        }

        ApplyColor(root, zoneName);

        // UTOPIA(마지막) 구간 추가 이동 옵션
        if (zoneName == "UTOPIA" && Random.value < 0.3f)
        {
            if (obs != null)
            {
                obs.isMoving = true;
                obs.movingAmplitude = Random.Range(0.4f, 1.0f);
                obs.movingFrequency = Random.Range(2f, 3.5f);
            }
        }
    }

    private void ApplyColor(GameObject root, string zoneName)
    {
        var sr = root.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            if (zoneColors.TryGetValue(zoneName, out Color color))
                sr.color = color;
            else
                sr.color = Color.red;
        }
    }
}