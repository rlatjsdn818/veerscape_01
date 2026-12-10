using UnityEngine;

/// <summary>
/// 카메라 제어:
/// - 플레이어 위치 추적 (X축 오프셋 +6)
/// - 장애물 회피(Near Miss) 시 화면 줌 대신 일관되고 가벼운 쉐이크(Shake) 효과만 발생
/// - 게임 오버 시 사망 쉐이크
/// </summary>
public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Camera Settings")]
    [Tooltip("기본 카메라 시야 크기 (고정)")]
    public float defaultOrthoSize = 5f;

    [Header("Follow Settings")]
    [Tooltip("플레이어 위치 기준 카메라 X 오프셋 (기본 6: 플레이어가 화면 왼쪽에 안정적으로 배치됨)")]
    public float targetOffsetX = 6f;
    [Tooltip("게임 시작 시 카메라 고정 최소 X 좌표 (플레이어가 등장 완료할 때까지 카메라 고정)")]
    public float minCameraX = 0f;

    [Header("Shake Settings")]
    [Tooltip("장애물(가시/톱니바퀴) Near Miss 시 가벼운 쉐이크 강도")]
    public float nearMissShakeIntensity = 0.08f;
    [Tooltip("Near Miss 쉐이크 지속 시간 (초)")]
    public float nearMissShakeDuration = 0.12f;

    [Tooltip("사망 시 쉐이크 강도")]
    public float deathShakeIntensity = 0.3f;
    [Tooltip("사망 쉐이크 지속 시간 (초)")]
    public float deathShakeDuration = 0.3f;
    public float shakeFrequency = 18f;

    [Header("Fever Shake")]
    [Tooltip("Fever 동안 계속되는 약한 지진 강도 (0 = 끔)")]
    public float feverShakeIntensity = 0.07f;
    public float feverShakeFrequency = 26f;
    private bool feverShaking;
    private FeverSystem fever;

    private Vector3 basePosition = new Vector3(0, 0, -10);
    
    private float currentShakeIntensity;
    private float shakeTimer;
    private float initialShakeDuration;

    private Camera cam;
    private Transform target;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;

        transform.position = basePosition;
        if (cam != null) cam.orthographicSize = defaultOrthoSize;

        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnNearMiss += HandleNearMiss;
            gm.OnGameOver += HandleGameOver;
            gm.OnGameStart += HandleGameStart;
        }
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnFeverChanged += HandleFever;
    }

    void HandleFever(bool on) { feverShaking = on; }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnNearMiss -= HandleNearMiss;
            gm.OnGameOver -= HandleGameOver;
            gm.OnGameStart -= HandleGameStart;
        }
        if (fever != null) fever.OnFeverChanged -= HandleFever;
    }

    void Update()
    {
        if (target == null)
        {
            var p = FindAnyObjectByType<PlayerController>();
            if (p != null) target = p.transform;
        }
        else
        {
            // 플레이어가 화면 밖(-12)에서 등장하여 기준 위치(-6)에 오기 전까지는 카메라는 minCameraX(0)에 고정됩니다.
            // 플레이어가 기준 위치(-6)에 도달해 앞으로 전진하기 시작하면 카메라가 부드럽게 추적합니다.
            float targetCamX = Mathf.Max(minCameraX, target.position.x + targetOffsetX);
            basePosition = new Vector3(targetCamX, 0f, -10f);
        }

        HandleShake();
    }

    private void HandleShake()
    {
        // Fever 동안 약한 지진 (다른 흔들림과 더해짐)
        Vector3 feverOffset = Vector3.zero;
        if (feverShaking && feverShakeIntensity > 0f)
        {
            float t = Time.unscaledTime * feverShakeFrequency;
            feverOffset = new Vector3(Mathf.PerlinNoise(t, 7.3f) * 2f - 1f, Mathf.PerlinNoise(3.1f, t) * 2f - 1f, 0f) * feverShakeIntensity;
        }

        if (shakeTimer > 0)
        {
            shakeTimer -= Time.unscaledDeltaTime;

            float xNoise = Mathf.PerlinNoise(Time.unscaledTime * shakeFrequency, 0f) * 2f - 1f;
            float yNoise = Mathf.PerlinNoise(0f, Time.unscaledTime * shakeFrequency) * 2f - 1f;

            float fadeProgress = Mathf.Clamp01(shakeTimer / Mathf.Max(0.001f, initialShakeDuration));
            float actualIntensity = currentShakeIntensity * fadeProgress;

            Vector3 shakeOffset = new Vector3(xNoise, yNoise, 0f) * actualIntensity;
            transform.position = basePosition + shakeOffset + feverOffset;
        }
        else
        {
            transform.position = basePosition + feverOffset;
        }
    }

    public void Shake(float intensity, float duration)
    {
        currentShakeIntensity = intensity;
        shakeTimer = duration;
        initialShakeDuration = duration;
    }

    void HandleNearMiss(int combo)
    {
        // 화면 확대(줌) 효과를 완전히 제거하고, 가볍고 경쾌한 쉐이크만 발생
        Shake(nearMissShakeIntensity, nearMissShakeDuration);
    }

    void HandleGameOver()
    {
        Shake(deathShakeIntensity, deathShakeDuration);
    }

    void HandleGameStart()
    {
        shakeTimer = 0f;
        feverShaking = false;
        basePosition = new Vector3(minCameraX, 0f, -10f);
        transform.position = basePosition;
        if (cam != null) cam.orthographicSize = defaultOrthoSize;
    }
}
