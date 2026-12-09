using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 단계(구간)가 바뀔 때 화면을 회색으로 덮었다가 걷어내는 전환 연출.
/// - 다음 단계 경계에 가까워지면 서서히 회색으로 덮임 (fadeOutTime)
/// - 단계가 바뀐 순간 잠깐 유지(holdTime) 후 서서히 밝아짐 (fadeInTime)
/// 게임 세계만 덮고 HUD(거리/샤드/Fever) 는 위에 그대로 보입니다. GameManagers 에 붙여 두세요.
/// (전환 구간에는 ObstacleSpawner 가 장애물을 만들지 않습니다)
/// </summary>
public class ZoneTransitionFader : MonoBehaviour
{
    [Tooltip("덮는 색")]
    public Color fadeColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [Tooltip("경계 도착 전, 회색으로 덮이는 데 걸리는 시간(초)")]
    public float fadeOutTime = 0.5f;
    [Tooltip("단계가 바뀐 뒤 회색 상태로 유지하는 시간(초)")]
    public float holdTime = 0.15f;
    [Tooltip("다시 밝아지는 데 걸리는 시간(초)")]
    public float fadeInTime = 0.7f;
    [Tooltip("HUD 보다 아래, 게임 화면보다 위에 그리기 위한 정렬 순서 (메인 Canvas 는 0)")]
    public int canvasSortingOrder = -50;

    private Image overlay;
    private GameManager gm;
    private float sinceChange = 99f;
    private bool ignoreNextZoneEvent;

    void Start()
    {
        gm = GameManager.Instance;
        Build();
        if (gm != null)
        {
            gm.OnGameStart += HandleGameStart;
            gm.OnZoneChanged += HandleZoneChanged;
        }
        ignoreNextZoneEvent = true; // 게임 시작 시 첫 단계 알림은 전환이 아님
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnZoneChanged -= HandleZoneChanged;
        }
    }

    private void Build()
    {
        var go = new GameObject("ZoneTransitionOverlay");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;

        var imgGO = new GameObject("Fade", typeof(RectTransform));
        imgGO.transform.SetParent(go.transform, false);
        var r = (RectTransform)imgGO.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        overlay = imgGO.AddComponent<Image>();
        overlay.raycastTarget = false;
        SetAlpha(0f);
    }

    private void HandleGameStart()
    {
        sinceChange = 99f;
        ignoreNextZoneEvent = true;
        SetAlpha(0f);
    }

    private void HandleZoneChanged(string zone)
    {
        if (ignoreNextZoneEvent) { ignoreNextZoneEvent = false; return; }
        sinceChange = 0f;
    }

    void Update()
    {
        if (gm == null || overlay == null) return;

        if (gm.CurrentState != GameManager.GameState.Playing)
        {
            // 게임오버 / 타이틀에서는 바로 걷어냄
            SetAlpha(Mathf.MoveTowards(overlay.color.a, 0f, Time.unscaledDeltaTime * 4f));
            return;
        }

        float a = 0f;

        // 1) 다음 경계에 다가가는 중: 남은 시간이 fadeOutTime 이하가 되면 점점 덮임
        float next = NextBoundary(gm.Distance);
        float speed = Mathf.Max(gm.CurrentScrollSpeed, 0.1f);
        if (next > 0f)
        {
            float timeLeft = (next - gm.Distance) / speed;
            if (timeLeft < fadeOutTime) a = Mathf.Max(a, 1f - Mathf.Clamp01(timeLeft / Mathf.Max(0.01f, fadeOutTime)));
        }

        // 2) 단계가 바뀐 직후: 잠깐 유지 후 서서히 밝아짐
        sinceChange += Time.deltaTime;
        if (sinceChange < holdTime) a = 1f;
        else if (sinceChange < holdTime + fadeInTime)
            a = Mathf.Max(a, 1f - (sinceChange - holdTime) / Mathf.Max(0.01f, fadeInTime));

        SetAlpha(Smooth(a));
    }

    /// <summary>현재 거리보다 뒤에 있는 가장 가까운 단계 경계 (없으면 -1)</summary>
    private static float NextBoundary(float distance)
    {
        for (int i = 1; i < DifficultyConfig.TierCount; i++)
        {
            float z = DifficultyConfig.GetTierAt(i).minDistance;
            if (z > distance) return z;
        }
        return -1f;
    }

    private static float Smooth(float x) => x * x * (3f - 2f * x);

    private void SetAlpha(float a)
    {
        var c = fadeColor;
        c.a = fadeColor.a * Mathf.Clamp01(a);
        overlay.color = c;
    }
}
