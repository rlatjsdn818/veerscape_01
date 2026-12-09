using UnityEngine;

/// <summary>
/// 단계 배경(ZoneBackdrop)이 특정 이미지일 때, 그 위에 빛 이미지를 겹쳐 미세하게 반짝이게 합니다.
/// ZoneBackdrop 오브젝트에 붙여 두면 됩니다. (배경과 같은 크기/위치를 그대로 따라감)
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BackdropTwinkle : MonoBehaviour
{
    [Tooltip("이 배경 이미지가 보일 때만 반짝임")]
    public Sprite matchSprite;
    [Tooltip("겹쳐서 반짝일 빛 이미지 (배경과 같은 크기)")]
    public Sprite glowSprite;

    [Header("잔잔한 일렁임")]
    [Range(0f, 1f)] public float minAlpha = 0.03f;
    [Range(0f, 1f)] public float maxAlpha = 0.18f;
    public float noiseSpeed = 1.6f;

    [Header("가끔 번쩍")]
    public Vector2 sparkleInterval = new Vector2(0.5f, 1.8f);
    [Range(0f, 1f)] public float sparkleStrength = 0.18f;
    [Tooltip("번쩍임이 사라지는 속도 (클수록 짧게)")]
    public float sparkleDecay = 7f;

    private SpriteRenderer backdrop;
    private SpriteRenderer glow;
    private float sparkle, sparkleTimer, seed;

    void Awake()
    {
        backdrop = GetComponent<SpriteRenderer>();
        var go = new GameObject("Twinkle");
        go.transform.SetParent(transform, false);
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = glowSprite;
        glow.enabled = false;
        seed = Random.value * 100f;
        sparkleTimer = Random.Range(sparkleInterval.x, sparkleInterval.y);
    }

    void LateUpdate()
    {
        bool active = backdrop.enabled && backdrop.sprite != null && backdrop.sprite == matchSprite && glowSprite != null;
        glow.enabled = active;
        if (!active) return;

        glow.sortingLayerID = backdrop.sortingLayerID;
        glow.sortingOrder = backdrop.sortingOrder + 1;

        float dt = Time.deltaTime;
        sparkleTimer -= dt;
        if (sparkleTimer <= 0f)
        {
            sparkle = 1f;
            sparkleTimer = Random.Range(sparkleInterval.x, sparkleInterval.y);
        }
        sparkle = Mathf.Max(0f, sparkle - sparkle * sparkleDecay * dt - 0.01f);

        float n = Mathf.PerlinNoise(seed, Time.time * noiseSpeed);
        float a = Mathf.Lerp(minAlpha, maxAlpha, n) + sparkle * sparkleStrength;
        glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a) * backdrop.color.a);
    }
}
