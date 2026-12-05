using UnityEngine;

/// <summary>
/// 타이틀 로고("Veerscape") 연출. 로고 오브젝트에 붙입니다.
/// - 화면이 켜질 때(OnEnable): 위에서 살짝 내려오며 커졌다가 제자리에 안착 + 페이드 인
/// - 그 뒤: 위아래로 잔잔하게 둥실둥실
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TitleLogoAnimator : MonoBehaviour
{
    [Header("Intro")]
    [Tooltip("등장 연출 시간(초)")]
    public float introDuration = 0.9f;
    [Tooltip("등장 시작 시 위로 떨어져 있는 거리")]
    public float introDropDistance = 90f;
    [Tooltip("등장 시작 크기 배율")]
    public float introStartScale = 0.7f;

    [Header("Idle")]
    [Tooltip("위아래로 움직이는 폭")]
    public float bobAmplitude = 8f;
    [Tooltip("한 번 오르내리는 데 걸리는 시간(초)")]
    public float bobPeriod = 2.8f;

    private RectTransform rt;
    private CanvasGroup group;
    private Vector2 basePos;
    private Vector3 baseScale;
    private bool captured;
    private float elapsed;

    void Awake() => Capture();

    private void Capture()
    {
        if (captured) return;
        rt = (RectTransform)transform;
        basePos = rt.anchoredPosition;
        baseScale = rt.localScale;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        captured = true;
    }

    void OnEnable()
    {
        Capture();
        elapsed = 0f;
        Apply(0f);
    }

    void OnDisable()
    {
        if (!captured) return;
        rt.anchoredPosition = basePos;
        rt.localScale = baseScale;
        group.alpha = 1f;
    }

    void Update()
    {
        // 씬 로드 직후 프레임이 길게 걸려도 등장 연출이 건너뛰어지지 않도록 프레임당 시간을 제한
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        Apply(elapsed);
    }

    private void Apply(float t)
    {
        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, introDuration));

        // 등장: 살짝 튕기듯 안착 (ease-out-back)
        float back = EaseOutBack(k);
        float yIntro = Mathf.LerpUnclamped(introDropDistance, 0f, back);
        float scale = Mathf.LerpUnclamped(introStartScale, 1f, back);

        // 잔잔한 둥실거림 (등장이 끝난 순간 0 에서 부드럽게 시작)
        float idleT = Mathf.Max(0f, t - introDuration);
        float blend = Mathf.Clamp01(idleT / 0.6f);
        float bob = Mathf.Sin(idleT * Mathf.PI * 2f / Mathf.Max(0.1f, bobPeriod)) * bobAmplitude * blend;

        rt.anchoredPosition = basePos + new Vector2(0f, yIntro + bob);
        rt.localScale = baseScale * scale;
        group.alpha = Mathf.Clamp01(k * 2.2f);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
