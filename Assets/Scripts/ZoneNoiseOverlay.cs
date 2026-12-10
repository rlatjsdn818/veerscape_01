using UnityEngine;

/// <summary>
/// 지정한 단계에서 화면 전체(배경)에 지글거리는 필름 노이즈를 덮습니다.
/// 노이즈 이미지 몇 장을 빠르게 번갈아 보여주고, 매번 무작위로 뒤집어 같은 무늬가 반복돼 보이지 않게 합니다.
/// 장애물/플레이어보다 뒤(Sorting Order), 배경보다 앞에 그려집니다. GameManagers 에 붙이세요.
/// </summary>
public class ZoneNoiseOverlay : MonoBehaviour
{
    [Tooltip("이 단계들에서만 노이즈가 보임")]
    public string[] zones = { "REALIZATION" };
    [Tooltip("번갈아 보여줄 노이즈 이미지들")]
    public Sprite[] frames;
    [Tooltip("초당 바뀌는 횟수")]
    public float fps = 24f;
    [Range(0f, 1f)] public float maxAlpha = 0.5f;
    [Tooltip("배경 레이어보다 크고, 장애물(0 이상)보다 작게")]
    public int sortingOrder = -1;
    public float fadeTime = 0.05f;

    private SpriteRenderer sr;
    private Camera cam;
    private float timer, alpha;
    private int index;

    void Start()
    {
        cam = Camera.main;
        var go = new GameObject("ZoneNoise");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        sr.enabled = false;
    }

    void LateUpdate()
    {
        if (sr == null) return;
        if (cam == null) { cam = Camera.main; if (cam == null) return; }

        float target = InZone() ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        sr.enabled = alpha > 0.001f && frames != null && frames.Length > 0;
        if (!sr.enabled) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = 1f / Mathf.Max(1f, fps);
            index = (index + 1 + Random.Range(0, frames.Length - 1)) % frames.Length;
            sr.sprite = frames[index];
            sr.flipX = Random.value < 0.5f;
            sr.flipY = Random.value < 0.5f;
        }

        // 카메라 화면을 꽉 채우도록 위치/크기 맞춤
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        sr.transform.position = new Vector3(c.x, c.y, 0f);
        if (sr.sprite != null)
        {
            Vector2 s = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(w / s.x * 1.05f, h / s.y * 1.05f, 1f);
        }
        sr.color = new Color(1f, 1f, 1f, alpha * maxAlpha);
    }

    private bool InZone()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.CurrentState == GameManager.GameState.Title || !DifficultyConfig.HasProfile) return false;
        string zone = DifficultyConfig.GetTier(gm.Distance).zoneName;
        foreach (var z in zones) if (string.Equals(z, zone, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
