using UnityEngine;

/// <summary>
/// 단계가 바뀔 때 배경(산 레이어, 구름, 하늘, 격자)에만 ZoneVisualProfile 색을 입히고,
/// 단계별로 배경 밝기 일렁임과 배경 깜빡임(글리치)을 줍니다.
/// 장애물, 플레이어, UI, 화면 후처리는 건드리지 않습니다.
/// </summary>
public class ZoneVisualController : MonoBehaviour
{
    [Tooltip("단계별 배경 연출 데이터")]
    public ZoneVisualProfile profile;

    [Header("Targets (배경만)")]
    [Tooltip("색을 입힐 패럴랙스 배경 레이어 (산 등)")]
    public ParallaxLayer[] backgroundLayers;
    [Tooltip("산 사이에 끼운 장식 레이어 (송전탑 등). 산과 같은 색/투명도를 따르고, 프로필에서 Hide Decor 를 켠 단계에서는 숨김")]
    public ParallaxLayer[] decorLayers;
    [Tooltip("구름 배경 (선택)")]
    public CloudBackground clouds;
    [Tooltip("하늘색을 바꿀 카메라 (선택, 배경색 사용)")]
    public Camera skyCamera;
    [Tooltip("격자선/먼지 색을 넘겨줄 BackgroundController (선택)")]
    public BackgroundController background;
    [Tooltip("단계 전용 배경 이미지(backdrop)를 보여줄 SpriteRenderer. 카메라 자식으로 두면 화면에 고정됩니다")]
    public SpriteRenderer backdropRenderer;

    private Color skyBase;
    private ZoneVisualProfile.ZoneVisual target;
    private float blend = 1f;

    private Color curLayer, curSky, curCloud, fromLayer, fromSky, fromCloud;
    private float curPulse, curPulseSpeed, fromPulse, fromPulseSpeed;
    private float pulsePhase;
    private float curBackdrop, fromBackdrop; // 0 = 원래 배경, 1 = backdrop 이미지
    private float curLayerAlpha = 1f, fromLayerAlpha = 1f; // 산 레이어 투명도
    private float curDecorAlpha = 1f, fromDecorAlpha = 1f; // 장식 레이어 투명도
    private bool layerCrossfade, layerSwapPending; // 산 레이어 이미지 교체 중 (페이드 아웃 → 교체 → 페이드 인)
    private Sprite appliedLayerSprite;

    private static float LayerVisible(ZoneVisualProfile.ZoneVisual z)
        => (z.backdrop == null || z.layerSprite != null) ? z.layerAlpha : 0f;

    private static float DecorVisible(ZoneVisualProfile.ZoneVisual z)
        => z.hideDecor ? 0f : LayerVisible(z); // 산 이미지를 바꾼 단계에서도 Hide Decor 가 꺼져 있으면 보임

    private void ApplyLayerSprite(Sprite s)
    {
        appliedLayerSprite = s;
        if (backgroundLayers == null) return;
        foreach (var l in backgroundLayers)
            if (l != null) l.SetSpriteOverride(s);
    }

    private float glitchCooldown, glitchTimer;
    private Color glitchColor;

    private GameManager gm;

    void Start()
    {
        if (skyCamera != null) skyBase = skyCamera.backgroundColor;

        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnZoneChanged += HandleZoneChanged;
            gm.OnGameStart += HandleGameStart;
        }

        if (profile != null) SnapTo(profile.First);
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnZoneChanged -= HandleZoneChanged;
            gm.OnGameStart -= HandleGameStart;
        }
    }

    private void HandleGameStart()
    {
        if (profile != null) SnapTo(profile.First);
    }

    private void HandleZoneChanged(string zoneName)
    {
        if (profile == null) return;
        var z = profile.Find(zoneName);
        if (z == null || z == target) return;

        fromLayer = curLayer; fromSky = curSky; fromCloud = curCloud;
        fromPulse = curPulse; fromPulseSpeed = curPulseSpeed;
        fromBackdrop = curBackdrop;
        fromLayerAlpha = curLayerAlpha;
        fromDecorAlpha = curDecorAlpha;
        layerCrossfade = layerSwapPending = z.layerSprite != appliedLayerSprite;
        target = z;
        if (z.backdrop != null && backdropRenderer != null) backdropRenderer.sprite = z.backdrop;
        blend = 0f;
        ResetGlitchCooldown();
    }

    private void SnapTo(ZoneVisualProfile.ZoneVisual z)
    {
        if (z == null) return;
        target = z;
        blend = 1f;
        curLayer = z.layerTint; curSky = z.skyTint; curCloud = z.cloudTint;
        curPulse = z.pulseAmount; curPulseSpeed = z.pulseSpeed;
        curBackdrop = z.backdrop != null ? 1f : 0f;
        curLayerAlpha = LayerVisible(z);
        curDecorAlpha = DecorVisible(z);
        layerCrossfade = layerSwapPending = false;
        ApplyLayerSprite(z.layerSprite);
        if (z.backdrop != null && backdropRenderer != null) backdropRenderer.sprite = z.backdrop;
        glitchTimer = 0f;
        ResetGlitchCooldown();
        Apply();
    }

    void Update()
    {
        if (target == null) return;

        // 1. 단계 전환 보간
        if (blend < 1f)
        {
            float dur = profile != null ? Mathf.Max(0.01f, profile.transitionDuration) : 1f;
            blend = Mathf.Min(1f, blend + Time.unscaledDeltaTime / dur);
            float t = blend * blend * (3f - 2f * blend);
            curLayer = Color.Lerp(fromLayer, target.layerTint, t);
            curSky = Color.Lerp(fromSky, target.skyTint, t);
            curCloud = Color.Lerp(fromCloud, target.cloudTint, t);
            curPulse = Mathf.Lerp(fromPulse, target.pulseAmount, t);
            curPulseSpeed = Mathf.Lerp(fromPulseSpeed, target.pulseSpeed, t);
            curBackdrop = Mathf.Lerp(fromBackdrop, target.backdrop != null ? 1f : 0f, t);
            curDecorAlpha = Mathf.Lerp(fromDecorAlpha, DecorVisible(target), t);

            if (layerCrossfade)
            {
                // 앞 절반: 사라짐, 중간에 이미지 교체, 뒤 절반: 나타남
                if (blend < 0.5f)
                    curLayerAlpha = Mathf.Lerp(fromLayerAlpha, 0f, blend * 2f);
                else
                {
                    if (layerSwapPending) { ApplyLayerSprite(target.layerSprite); layerSwapPending = false; }
                    curLayerAlpha = Mathf.Lerp(0f, LayerVisible(target), (blend - 0.5f) * 2f);
                }
            }
            else
            {
                curLayerAlpha = Mathf.Lerp(fromLayerAlpha, LayerVisible(target), t);
            }
        }

        // 2. 밝기 일렁임 / 글리치 (scaled time: 일시정지 시 멈춤)
        pulsePhase += Time.deltaTime * curPulseSpeed * Mathf.PI * 2f;
        UpdateGlitch();

        Apply();
    }

    private void UpdateGlitch()
    {
        bool playing = gm != null && gm.CurrentState == GameManager.GameState.Playing && !gm.IsPaused;
        if (!playing || target.glitchIntervalMax <= 0f || target.glitchStrength <= 0f)
        {
            glitchTimer = 0f;
            return;
        }

        if (glitchTimer > 0f)
        {
            glitchTimer -= Time.deltaTime;
            return;
        }

        glitchCooldown -= Time.deltaTime;
        if (glitchCooldown <= 0f)
        {
            float s = target.glitchStrength;
            glitchTimer = Random.Range(0.05f, 0.15f) * (0.5f + s);
            // 배경이 순간적으로 엉뚱한 색/밝기로 튐
            glitchColor = Color.Lerp(curLayer, Color.HSVToRGB(Random.value, 0.7f, Random.Range(0.05f, 1.2f)), s);
            ResetGlitchCooldown();
        }
    }

    private void ResetGlitchCooldown()
    {
        if (target == null) return;
        float min = Mathf.Max(0.1f, target.glitchIntervalMin);
        float max = Mathf.Max(min, target.glitchIntervalMax);
        glitchCooldown = Random.Range(min, max);
    }

    private void Apply()
    {
        // 일렁임: 0 ~ pulseAmount 만큼 어두워졌다 돌아옴
        float pulse = 1f - curPulse * (0.5f + 0.5f * Mathf.Sin(pulsePhase));
        bool glitching = glitchTimer > 0f;

        Color layer = glitching ? glitchColor : curLayer * pulse;
        layer.a = curLayerAlpha;
        Color sky = (glitching ? Color.Lerp(curSky, glitchColor, 0.5f) : curSky * pulse);
        sky.a = 1f;

        if (backgroundLayers != null)
        {
            foreach (var l in backgroundLayers)
                if (l != null) l.SetTint(layer);
        }
        if (decorLayers != null)
        {
            Color decor = layer;
            decor.a = curDecorAlpha;
            foreach (var l in decorLayers)
                if (l != null) l.SetTint(decor);
        }
        if (clouds != null)
        {
            Color c = curCloud;
            if (glitching) c.a *= 0.3f;
            c.a *= 1f - curBackdrop;
            clouds.SetTint(c);
        }
        if (skyCamera != null)
        {
            Color s = skyBase * sky;
            s.a = skyBase.a;
            skyCamera.backgroundColor = s;
        }
        if (background != null) background.SetExternalZoneColor(target.gridColor);

        if (backdropRenderer != null)
        {
            bool show = curBackdrop > 0.001f && backdropRenderer.sprite != null;
            backdropRenderer.enabled = show;
            if (show)
            {
                // backdrop 이미지는 원래 색 그대로, 일렁임/글리치만 적용
                Color b = glitching ? Color.Lerp(Color.white, glitchColor, 0.6f) : Color.white * pulse;
                b.a = curBackdrop;
                backdropRenderer.color = b;
                FitBackdropToCamera();
            }
        }
    }

    /// <summary>backdrop 이미지가 화면을 빈틈없이 덮도록 크기 조절 (비율 유지, 넘치는 쪽은 잘림)</summary>
    private void FitBackdropToCamera()
    {
        var cam = skyCamera != null ? skyCamera : Camera.main;
        var sprite = backdropRenderer.sprite;
        if (cam == null || !cam.orthographic || sprite == null) return;

        float viewH = cam.orthographicSize * 2f;
        float viewW = viewH * cam.aspect;
        Vector2 size = sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;

        float s = Mathf.Max(viewW / size.x, viewH / size.y) * 1.02f;
        Transform t = backdropRenderer.transform;
        Vector3 parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(s / Mathf.Max(0.0001f, parentScale.x), s / Mathf.Max(0.0001f, parentScale.y), 1f);
    }
}
