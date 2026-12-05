using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 이동 잔상(Trail) 제어:
/// - 트레일이 항상 플레이어 스프라이트 뒤에 그려지도록 정렬 순서(Sorting Order) 보장
/// - 게임 리트라이/시작 시 이전 트레일 자국 깨끗하게 초기화(Clear)
/// - 커스터마이즈에서 고른 트레일 스타일 적용 (기본 / 불 / 전기 / 무지개 / 하트)
///   기본 스타일은 인스펙터에 설정된 TrailRenderer 값을 그대로 사용합니다.
///   나머지 스타일의 파티클·번개는 런타임에 자식 오브젝트로 생성됩니다 (에셋 불필요).
/// </summary>
public class TrailController : MonoBehaviour
{
    private TrailRenderer trail;

    [Tooltip("비워두면 커스터마이즈에서 고른 트레일을 따라감. 값이 있으면 이 스타일로 고정 (타이틀 배경 공 등)")]
    public string fixedStyle;

    // 인스펙터 원래 값 (기본 스타일 복원용)
    private Gradient originalGradient;
    private AnimationCurve originalWidthCurve;
    private float originalWidthMultiplier;
    private bool captured;

    private string activeStyle;
    private readonly List<GameObject> effectObjects = new List<GameObject>();
    private readonly List<ParticleSystem> effectParticles = new List<ParticleSystem>();

    // 불: 너비 일렁임
    private float flickerBaseWidth;

    // 무지개: 색 흐름
    private Gradient rainbowGradient;
    private GradientColorKey[] rainbowColorKeys;
    private float rainbowHue;

    // 전기: 번개 라인
    private LineRenderer[] bolts;
    private float boltTimer;
    private Vector3[] trailPoints = new Vector3[256];
    private readonly List<Vector3> boltPath = new List<Vector3>(64);
    private readonly List<float> boltPathLen = new List<float>(64);

    void Awake()
    {
        trail = GetComponent<TrailRenderer>();
        if (trail != null) trail.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        CreateBallMask();
        CaptureOriginal();
        EnsureSortingOrder();
    }

    void Start()
    {
        EnsureSortingOrder();

        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart += HandleGameStart;
            gm.OnGameOver += HandleGameOver;
        }

        if (!string.IsNullOrEmpty(fixedStyle))
        {
            ApplyStyle(fixedStyle);
            return;
        }
        TrailStyleManager.OnStyleChanged += ApplyStyle;
        ApplyStyle(TrailStyleManager.CurrentId);
    }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnGameOver -= HandleGameOver;
        }
        TrailStyleManager.OnStyleChanged -= ApplyStyle;
    }

    void HandleGameStart()
    {
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
        foreach (var ps in effectParticles)
        {
            if (ps != null) ps.Clear(true);
        }
        HideBolts();
    }

    /// <summary>사망 시 트레일과 트레일 이펙트를 즉시 없앰</summary>
    void HandleGameOver()
    {
        if (trail != null)
        {
            trail.emitting = false;
            trail.Clear();
        }
        foreach (var ps in effectParticles)
        {
            if (ps != null) ps.Clear(true);
        }
        HideBolts();
    }

    // ───────────────────────────── 공 안쪽 가리기 ─────────────────────────────
    // 입 벌린 공처럼 투명한 부분이 있는 스킨에서 공 안으로 트레일이 비쳐 보이지 않도록,
    // 공 크기의 원형 SpriteMask 를 깔고 트레일/트레일 이펙트는 마스크 밖에서만 보이게 함.

    [Tooltip("트레일을 가리는 원 크기 (공 지름 대비 비율)")]
    [Range(0.5f, 1.2f)] public float ballMaskScale = 0.97f;

    private SpriteRenderer body;
    private SpriteMask ballMask;
    private static Sprite circleSprite;

    private static Sprite CircleSprite
    {
        get
        {
            if (circleSprite != null) return circleSprite;
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "BallMaskCircle", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            var px = new Color32[N * N];
            float r = N * 0.5f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                px[y * N + x] = dx * dx + dy * dy <= r * r ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            circleSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N); // 지름 1 유닛
            circleSprite.hideFlags = HideFlags.DontSave;
            return circleSprite;
        }
    }

    private void CreateBallMask()
    {
        body = GetComponent<SpriteRenderer>();
        if (body == null) return;
        var go = new GameObject("BallTrailMask");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        ballMask = go.AddComponent<SpriteMask>();
        ballMask.sprite = CircleSprite;
        ballMask.alphaCutoff = 0.5f;
        UpdateBallMask();
    }

    private void UpdateBallMask()
    {
        if (ballMask == null || body == null) return;
        bool show = body.enabled && body.sprite != null;
        ballMask.enabled = show;
        if (!show) return;
        // 공 스프라이트 크기(로컬)에 맞춤 → 공 스케일/스킨이 바뀌어도 따라감
        Vector3 size = body.sprite.bounds.size;
        float d = Mathf.Min(size.x, size.y) * ballMaskScale;
        ballMask.transform.localPosition = body.sprite.bounds.center;
        ballMask.transform.localRotation = Quaternion.identity;
        ballMask.transform.localScale = new Vector3(d, d, 1f);
    }

    void LateUpdate() => UpdateBallMask();

    void Update()
    {
        if (trail == null || Time.deltaTime <= 0f) return; // 일시정지 중엔 멈춤

        switch (activeStyle)
        {
            case TrailStyles.Fire:
                // 불꽃처럼 너비가 살짝 일렁임
                float n = Mathf.PerlinNoise(Time.time * 11f, 0.37f);
                trail.widthMultiplier = flickerBaseWidth * (0.85f + 0.3f * n);
                break;

            case TrailStyles.Rainbow:
                rainbowHue = Mathf.Repeat(rainbowHue + Time.deltaTime * 0.45f, 1f);
                for (int i = 0; i < rainbowColorKeys.Length; i++)
                {
                    float t = i / (float)(rainbowColorKeys.Length - 1);
                    rainbowColorKeys[i] = new GradientColorKey(Color.HSVToRGB(Mathf.Repeat(rainbowHue + t * 0.85f, 1f), 0.8f, 1f), t);
                }
                rainbowGradient.colorKeys = rainbowColorKeys;
                trail.colorGradient = rainbowGradient;
                break;

            case TrailStyles.Electric:
                boltTimer -= Time.deltaTime;
                if (boltTimer <= 0f)
                {
                    boltTimer = Random.Range(0.03f, 0.07f);
                    RegenerateBolts();
                }
                break;
        }
    }

    // ───────────────────────────── 스타일 적용 ─────────────────────────────

    public void ApplyStyle(string id)
    {
        if (trail == null) return;

        ClearEffects();
        RestoreOriginal();
        activeStyle = id;

        switch (id)
        {
            case TrailStyles.Fire: SetupFire(); break;
            case TrailStyles.Electric: SetupElectric(); break;
            case TrailStyles.Rainbow: SetupRainbow(); break;
            case TrailStyles.Hearts: SetupHearts(); break;
            case TrailStyles.Melody: SetupMelody(); break;
            case TrailStyles.Money: SetupMoney(); break;
            default: activeStyle = TrailStyles.Default; break;
        }
    }

    private void SetupFire()
    {
        trail.colorGradient = MakeGradient(
            new[] { Key(1f, 0.97f, 0.7f, 0f), Key(1f, 0.68f, 0.15f, 0.18f), Key(0.95f, 0.28f, 0.05f, 0.5f), Key(0.45f, 0.06f, 0.02f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0.85f, 0.35f), Alpha(0f, 1f) });
        flickerBaseWidth = originalWidthMultiplier * 1.1f;
        trail.widthMultiplier = flickerBaseWidth;

        // 불꽃 몸통 (크고 부드러운 주황 덩어리)
        var flame = CreateParticles("FireFlame", TrailAssets.SoftDot, 0);
        var m = flame.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f, 0.55f), new Color(1f, 0.8f, 0.25f, 0.55f));
        m.gravityModifier = -0.08f;
        SetEmission(flame, 12f, 0.22f);
        SetColorOverLifetime(flame, MakeGradient(
            new[] { Key(1f, 0.9f, 0.5f, 0f), Key(1f, 0.45f, 0.1f, 0.5f), Key(0.6f, 0.1f, 0.05f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0.6f, 0.5f), Alpha(0f, 1f) }));
        SetSizeOverLifetime(flame, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
        flame.Play();

        // 튀는 불씨
        var embers = CreateParticles("FireEmbers", TrailAssets.SoftDot, 2);
        m = embers.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.45f), new Color(1f, 0.5f, 0.1f));
        m.gravityModifier = -0.15f; // 위로 떠오름
        SetEmission(embers, 6f, 0.3f);
        SetColorOverLifetime(embers, MakeGradient(
            new[] { Key(1f, 1f, 0.8f, 0f), Key(1f, 0.6f, 0.2f, 0.4f), Key(0.7f, 0.15f, 0.05f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0.9f, 0.6f), Alpha(0f, 1f) }));
        SetSizeOverLifetime(embers, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
        embers.Play();
    }

    private void SetupElectric()
    {
        trail.colorGradient = MakeGradient(
            new[] { Key(1f, 1f, 1f, 0f), Key(0.45f, 0.85f, 1f, 0.15f), Key(0.15f, 0.45f, 1f, 0.6f), Key(0.1f, 0.2f, 0.9f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0.7f, 0.3f), Alpha(0f, 1f) });
        trail.widthMultiplier = originalWidthMultiplier * 0.55f;

        // 번개 줄기 2개
        bolts = new LineRenderer[2];
        for (int i = 0; i < bolts.Length; i++)
        {
            var go = NewEffectObject("ElectricBolt" + i);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = TrailAssets.LineMaterial;
            lr.sortingLayerID = trail.sortingLayerID;
            lr.sortingOrder = TrailSortingOrder + 1;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.textureMode = LineTextureMode.Stretch;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            lr.widthMultiplier = i == 0 ? 0.075f : 0.05f;
            lr.colorGradient = MakeGradient(
                new[] { Key(1f, 1f, 1f, 0f), Key(0.6f, 0.9f, 1f, 0.4f), Key(0.3f, 0.6f, 1f, 1f) },
                new[] { Alpha(1f, 0f), Alpha(0.8f, 0.5f), Alpha(0f, 1f) });
            lr.positionCount = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            bolts[i] = lr;
        }
        boltTimer = 0f;

        // 스파크
        var sparks = CreateParticles("ElectricSparks", TrailAssets.SoftDot, 2);
        var m = sparks.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        m.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.45f, 0.85f, 1f));
        SetEmission(sparks, 2.5f, 0.2f);
        SetColorOverLifetime(sparks, MakeGradient(
            new[] { Key(1f, 1f, 1f, 0f), Key(0.3f, 0.7f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0f, 1f) }));
        sparks.Play();
    }

    private void SetupRainbow()
    {
        rainbowColorKeys = new GradientColorKey[7]; // Gradient 최대 8키
        rainbowGradient = new Gradient();
        rainbowGradient.mode = GradientMode.Blend;
        rainbowGradient.SetKeys(
            new[] { Key(1f, 0f, 0f, 0f), Key(0f, 0f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0.9f, 0.4f), Alpha(0f, 1f) });
        rainbowHue = 0f;

        // 반짝이
        var sparkles = CreateParticles("RainbowSparkles", TrailAssets.SoftDot, 2);
        var m = sparkles.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        var rainbow = new Gradient();
        rainbow.SetKeys(
            new[] { Key(1f, 0.3f, 0.3f, 0f), Key(1f, 0.9f, 0.3f, 0.25f), Key(0.4f, 1f, 0.5f, 0.5f), Key(0.4f, 0.6f, 1f, 0.75f), Key(0.85f, 0.45f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(1f, 1f) });
        m.startColor = new ParticleSystem.MinMaxGradient(rainbow) { mode = ParticleSystemGradientMode.RandomColor };
        SetEmission(sparkles, 2.5f, 0.35f);
        SetColorOverLifetime(sparkles, MakeGradient(
            new[] { Key(1f, 1f, 1f, 0f), Key(1f, 1f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(0f, 1f) }));
        SetSizeOverLifetime(sparkles, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
        sparkles.Play();
    }

    private void SetupHearts()
    {
        trail.colorGradient = MakeGradient(
            new[] { Key(1f, 0.78f, 0.9f, 0f), Key(1f, 0.48f, 0.72f, 0.4f), Key(0.95f, 0.3f, 0.6f, 1f) },
            new[] { Alpha(0.85f, 0f), Alpha(0.5f, 0.5f), Alpha(0f, 1f) });
        trail.widthMultiplier = originalWidthMultiplier * 0.8f;

        var hearts = CreateParticles("PinkHearts", TrailAssets.Heart, 3);
        var m = hearts.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        m.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f); // 라디안 (약 ±20°)
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.4f, 0.65f), new Color(1f, 0.72f, 0.86f));
        m.gravityModifier = -0.03f; // 살짝 떠오름
        SetEmission(hearts, 2.2f, 0.25f);
        SetColorOverLifetime(hearts, MakeGradient(
            new[] { Key(1f, 1f, 1f, 0f), Key(1f, 1f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(1f, 0.6f), Alpha(0f, 1f) }));
        SetSizeOverLifetime(hearts, new AnimationCurve(
            new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1.1f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
        hearts.Play();
    }

    private void SetupMelody()
    {
        trail.colorGradient = MakeGradient(
            new[] { Key(1f, 0.97f, 0.6f, 0f), Key(1f, 0.85f, 0.25f, 0.35f), Key(1f, 0.68f, 0.08f, 1f) },
            new[] { Alpha(0.95f, 0f), Alpha(0.6f, 0.45f), Alpha(0f, 1f) });
        trail.widthMultiplier = originalWidthMultiplier * 0.6f;

        // 음표가 둥실둥실 물결치며 떠오름
        foreach (var (tex, rate) in new[] { (TrailAssets.Note, 1.2f), (TrailAssets.DoubleNote, 0.8f) })
        {
            var notes = CreateParticles("MelodyNotes_" + tex.name, tex, 3);
            var m = notes.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.15f), new Color(1f, 0.95f, 0.5f));
            m.gravityModifier = -0.06f; // 살짝 떠오름
            SetEmission(notes, rate, 0.25f);

            var noise = notes.noise; // 선율처럼 흔들흔들
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;
            noise.scrollSpeed = 0.6f;
            noise.damping = true;

            SetColorOverLifetime(notes, MakeGradient(
                new[] { Key(1f, 1f, 1f, 0f), Key(1f, 1f, 1f, 1f) },
                new[] { Alpha(1f, 0f), Alpha(1f, 0.6f), Alpha(0f, 1f) }));
            SetSizeOverLifetime(notes, new AnimationCurve(
                new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1.1f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.6f)));
            notes.Play();
        }
    }

    private void SetupMoney()
    {
        trail.colorGradient = MakeGradient(
            new[] { Key(0.7f, 1f, 0.6f, 0f), Key(0.35f, 0.8f, 0.35f, 0.35f), Key(0.12f, 0.45f, 0.18f, 1f) },
            new[] { Alpha(0.9f, 0f), Alpha(0.55f, 0.45f), Alpha(0f, 1f) });
        trail.widthMultiplier = originalWidthMultiplier * 0.75f;

        // 흩뿌려지는 지폐: 사방으로 튀었다가 빙글빙글 돌며 떨어짐
        var bills = CreateParticles("MoneyBills", TrailAssets.Banknote, 3);
        var m = bills.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.55f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startColor = Color.white; // 텍스처 자체 색 사용
        m.gravityModifier = 0.35f;  // 팔랑팔랑 떨어짐
        SetEmission(bills, 2.2f, 0.25f);

        var rot = bills.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        // 지폐가 뒤집히듯 가로 폭이 출렁임
        var sol = bills.sizeOverLifetime;
        sol.enabled = true;
        sol.separateAxes = true;
        sol.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.2f, 0.25f), new Keyframe(0.4f, 1f), new Keyframe(0.6f, 0.25f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.4f)));
        sol.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.6f)));
        sol.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));

        SetColorOverLifetime(bills, MakeGradient(
            new[] { Key(1f, 1f, 1f, 0f), Key(1f, 1f, 1f, 1f) },
            new[] { Alpha(1f, 0f), Alpha(1f, 0.7f), Alpha(0f, 1f) }));
        bills.Play();
    }

    // ───────────────────────────── 전기 번개 ─────────────────────────────

    private void RegenerateBolts()
    {
        if (bolts == null) return;

        int count = trail.positionCount;
        if (count < 2) { HideBolts(); return; }
        if (trailPoints.Length < count) trailPoints = new Vector3[Mathf.NextPowerOfTwo(count)];
        count = trail.GetPositions(trailPoints);

        // 공 쪽(최신) 끝 찾기
        Vector3 head = transform.position;
        bool newestLast = (trailPoints[count - 1] - head).sqrMagnitude <= (trailPoints[0] - head).sqrMagnitude;

        // 공에서부터 뒤쪽으로 최대 maxLen 길이만큼 경로 수집
        const float maxLen = 3.2f;
        boltPath.Clear();
        boltPathLen.Clear();
        boltPath.Add(head);
        boltPathLen.Add(0f);
        float total = 0f;
        for (int k = 0; k < count && total < maxLen; k++)
        {
            Vector3 p = trailPoints[newestLast ? count - 1 - k : k];
            float seg = Vector3.Distance(boltPath[boltPath.Count - 1], p);
            if (seg < 0.0001f) continue;
            total += seg;
            boltPath.Add(p);
            boltPathLen.Add(total);
        }
        if (total < 0.2f) { HideBolts(); return; }

        const int segments = 12;
        const float amplitude = 0.26f;
        for (int b = 0; b < bolts.Length; b++)
        {
            var lr = bolts[b];
            if (lr == null) continue;
            if (Random.value < 0.2f) { lr.positionCount = 0; continue; } // 깜빡임

            lr.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                SamplePath(t * total, out Vector3 pos, out Vector3 dir);
                Vector3 normal = new Vector3(-dir.y, dir.x, 0f);
                float offset = i == 0 ? 0f : Random.Range(-1f, 1f) * amplitude * (0.3f + 0.7f * t);
                lr.SetPosition(i, pos + normal * offset);
            }
        }
    }

    private void SamplePath(float dist, out Vector3 pos, out Vector3 dir)
    {
        for (int i = 1; i < boltPath.Count; i++)
        {
            if (boltPathLen[i] >= dist || i == boltPath.Count - 1)
            {
                float segLen = boltPathLen[i] - boltPathLen[i - 1];
                float f = segLen > 0f ? Mathf.Clamp01((dist - boltPathLen[i - 1]) / segLen) : 0f;
                pos = Vector3.Lerp(boltPath[i - 1], boltPath[i], f);
                dir = (boltPath[i] - boltPath[i - 1]).normalized;
                return;
            }
        }
        pos = boltPath[0];
        dir = Vector3.left;
    }

    private void HideBolts()
    {
        if (bolts == null) return;
        foreach (var lr in bolts) if (lr != null) lr.positionCount = 0;
    }

    // ───────────────────────────── 공통 도우미 ─────────────────────────────

    private void CaptureOriginal()
    {
        if (captured || trail == null) return;
        originalGradient = trail.colorGradient;
        originalWidthCurve = trail.widthCurve;
        originalWidthMultiplier = trail.widthMultiplier;
        captured = true;
    }

    private void RestoreOriginal()
    {
        if (!captured) return;
        trail.colorGradient = originalGradient;
        trail.widthCurve = originalWidthCurve;
        trail.widthMultiplier = originalWidthMultiplier;
    }

    private void ClearEffects()
    {
        foreach (var go in effectObjects)
        {
            if (go != null) Destroy(go);
        }
        effectObjects.Clear();
        effectParticles.Clear();
        bolts = null;
    }

    private GameObject NewEffectObject(string name)
    {
        var go = new GameObject(name);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        effectObjects.Add(go);
        return go;
    }

    /// <summary>월드 공간에 남는 파티클 시스템 생성 (이동 거리에 비례해 방출)</summary>
    private ParticleSystem CreateParticles(string name, Texture2D tex, int sortingOrder)
    {
        var go = NewEffectObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 300;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 1f;
        shape.arc = 360f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = TrailAssets.GetParticleMaterial(tex);
        r.sortingLayerID = trail.sortingLayerID;
        r.sortingOrder = TrailSortingOrder + 1; // 공(5)보다 뒤, 트레일보다 앞
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;

        effectParticles.Add(ps);
        return ps;
    }

    private static void SetEmission(ParticleSystem ps, float perUnit, float radius)
    {
        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.rateOverDistance = perUnit;
        var shape = ps.shape;
        shape.radius = radius;
    }

    private static void SetColorOverLifetime(ParticleSystem ps, Gradient g)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    private static void SetSizeOverLifetime(ParticleSystem ps, AnimationCurve curve)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    private static GradientColorKey Key(float r, float g, float b, float t) => new GradientColorKey(new Color(r, g, b), t);
    private static GradientAlphaKey Alpha(float a, float t) => new GradientAlphaKey(a, t);

    private static Gradient MakeGradient(GradientColorKey[] colors, GradientAlphaKey[] alphas)
    {
        var g = new Gradient();
        g.mode = GradientMode.Blend;
        g.SetKeys(colors, alphas);
        return g;
    }

    /// <summary>
    /// 트레일 Sorting Order: 바닥/천장(2)보다 앞, 공(5)보다 뒤. 트레일 효과(파티클/번개)는 +1.
    /// </summary>
    private const int TrailSortingOrder = 3;

    /// <summary>
    /// 트레일이 바닥보다 앞, 플레이어 스프라이트보다는 무조건 뒤에 오도록 렌더링 순서를 설정합니다.
    /// </summary>
    private void EnsureSortingOrder()
    {
        if (trail != null)
        {
            trail.sortingOrder = TrailSortingOrder;
        }

        var sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sortingOrder <= 0)
        {
            sr.sortingOrder = 5;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureSortingOrder();
    }
#endif
}
