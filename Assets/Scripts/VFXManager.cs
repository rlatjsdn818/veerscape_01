using UnityEngine;

/// <summary>
/// 유니티 Particle System 프리팹 제어 매니저
/// </summary>
public class VFXManager : MonoBehaviour
{
    public static VFXManager Instance { get; private set; }

    [Header("Particle System Prefabs")]
    public ParticleSystem bounceEffectPrefab;
    [Tooltip("클릭 파티클 - 노란색 (커스터마이즈 INPUT 의 Yellow). 하얀색 / 보라색 마름모도 이 이펙트를 바탕으로 만들어짐")]
    public ParticleSystem clickEffectPrefab;
    public ParticleSystem nearMissEffectPrefab;
    public ParticleSystem deathEffectPrefab;
    public ParticleSystem shardCollectEffectPrefab;

    [Header("Click Effects (커스터마이즈 INPUT)")]
    [Tooltip("클릭 파티클 - 피 터지는 효과")]
    public ParticleSystem clickBloodPrefab;
    [Tooltip("클릭 파티클 - 불 터지는 효과")]
    public ParticleSystem clickFirePrefab;
    [Tooltip("클릭 파티클 - 전기 터지는 효과")]
    public ParticleSystem clickElectricPrefab;
    [Tooltip("보라색 마름모 효과의 색")]
    public Color diamondColor = new Color(0.68f, 0.3f, 1f, 1f);

    [Header("Gore Death (후반 단계 사망 연출)")]
    [Tooltip("사망 위치에서 크게 터지는 피 (예: CFXR2 Blood Shape Splash)")]
    public ParticleSystem goreSplashPrefab;
    [Tooltip("사방으로 뿜어지는 피 줄기 (예: CFXR2 Blood (Directional))")]
    public ParticleSystem goreSprayPrefab;
    public float goreSplashScale = 2.5f;
    public int goreSprayCount = 7;
    public float goreSprayScale = 1.8f;

    // 노란색 이펙트를 색만 바꿔 만든 런타임 템플릿 (비활성 부모 아래 보관)
    private Transform templateRoot;
    private ParticleSystem whiteTemplate, diamondTemplate;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void SpawnBounceEffect(Vector3 position)
    {
        PlayParticle(bounceEffectPrefab, position);
    }

    /// <summary>플레이어가 눌렀을 때: 커스터마이즈에서 고른 파티클</summary>
    public void SpawnClickEffect(Vector3 position)
    {
        PlayParticle(GetClickEffect(ClickEffectManager.CurrentId), position);
    }

    public void SpawnNearMissEffect(Vector3 position)
    {
        PlayParticle(nearMissEffectPrefab, position);
    }

    public void SpawnDeathEffect(Vector3 position)
    {
        PlayParticle(deathEffectPrefab, position);
    }

    /// <summary>후반 단계 사망: 피가 크게 터지고 사방으로 뿜어져 나감</summary>
    public void SpawnGoreDeath(Vector3 position)
    {
        if (goreSplashPrefab != null)
        {
            PlayScaled(goreSplashPrefab, position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), goreSplashScale);
            PlayScaled(goreSplashPrefab, position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), goreSplashScale * 0.65f);
        }
        if (goreSprayPrefab != null)
        {
            float step = 360f / Mathf.Max(1, goreSprayCount);
            for (int i = 0; i < goreSprayCount; i++)
            {
                float a = i * step + Random.Range(-step * 0.4f, step * 0.4f);
                PlayScaled(goreSprayPrefab, position, Quaternion.Euler(0f, 0f, a), goreSprayScale * Random.Range(0.8f, 1.2f));
            }
        }
        if (goreSplashPrefab == null && goreSprayPrefab == null) SpawnDeathEffect(position);
    }

    private void PlayScaled(ParticleSystem prefab, Vector3 position, Quaternion rotation, float scale)
    {
        ParticleSystem ps = Instantiate(prefab, position, rotation);
        if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
        ps.transform.localScale = Vector3.one * scale;
        float life = 0f;
        foreach (var p in ps.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = p.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy; // 크기를 키운 만큼 파티클도 커지게
            life = Mathf.Max(life, main.duration + main.startLifetime.constantMax);
        }
        ps.Play(true);
        Destroy(ps.gameObject, life + 0.5f);
    }

    public void SpawnShardCollectEffect(Vector3 position)
    {
        if (shardCollectEffectPrefab != null)
        {
            PlayParticle(shardCollectEffectPrefab, position);
        }
        else if (clickEffectPrefab != null)
        {
            PlayParticle(clickEffectPrefab, position);
        }
    }

    private ParticleSystem GetClickEffect(string id)
    {
        ParticleSystem ps = null;
        switch (id)
        {
            case ClickEffects.Yellow: ps = clickEffectPrefab; break;
            case ClickEffects.Blood: ps = clickBloodPrefab; break;
            case ClickEffects.Fire: ps = clickFirePrefab; break;
            case ClickEffects.Electric: ps = clickElectricPrefab; break;
            case ClickEffects.Diamond: ps = DiamondTemplate; break;
        }
        if (ps == null) ps = WhiteTemplate;       // 기본(하얀색) 또는 프리팹 미할당
        if (ps == null) ps = clickEffectPrefab;
        return ps;
    }

    private void PlayParticle(ParticleSystem prefab, Vector3 position)
    {
        if (prefab == null) return;

        ParticleSystem ps = Instantiate(prefab, position, Quaternion.identity);
        if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
        ps.Play();

        float duration = ps.main.duration + ps.main.startLifetime.constantMax;
        Destroy(ps.gameObject, duration);
    }

    // ───────────────────────────── 런타임 템플릿 ─────────────────────────────

    private Transform TemplateRoot
    {
        get
        {
            if (templateRoot == null)
            {
                var go = new GameObject("ClickEffectTemplates");
                go.SetActive(false); // 자식 템플릿이 재생되거나 스스로 사라지지 않도록
                go.transform.SetParent(transform, false);
                templateRoot = go.transform;
            }
            return templateRoot;
        }
    }

    /// <summary>하얀색: 노란색 이펙트를 흰색으로 물들인 복사본</summary>
    private ParticleSystem WhiteTemplate
    {
        get
        {
            if (whiteTemplate == null && clickEffectPrefab != null)
            {
                whiteTemplate = Instantiate(clickEffectPrefab, TemplateRoot);
                whiteTemplate.name = "Click_White";
                Recolor(whiteTemplate.gameObject, Color.white);
            }
            return whiteTemplate;
        }
    }

    /// <summary>보라색 마름모: 노란색 이펙트를 보라색으로 물들이고, 빛나는 마름모 파편을 추가</summary>
    private ParticleSystem DiamondTemplate
    {
        get
        {
            if (diamondTemplate == null && clickEffectPrefab != null)
            {
                diamondTemplate = Instantiate(clickEffectPrefab, TemplateRoot);
                diamondTemplate.name = "Click_Diamond";
                Recolor(diamondTemplate.gameObject, diamondColor);
                AddDiamondShards(diamondTemplate);
            }
            return diamondTemplate;
        }
    }

    private void AddDiamondShards(ParticleSystem parent)
    {
        var go = new GameObject("Diamonds");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.playOnAwake = false; // 부모가 재생할 때 같이 재생
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
        Color.RGBToHSV(diamondColor, out float h, out float s, out float v);
        main.startColor = new ParticleSystem.MinMaxGradient(diamondColor, Color.HSVToRGB(h, s * 0.45f, 1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 30;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        shape.radiusThickness = 1f;
        shape.arc = 360f;
        shape.alignToDirection = true; // 마름모 끝이 날아가는 방향을 향함

        var vel = ps.limitVelocityOverLifetime; // 퍽 터졌다가 감속
        vel.enabled = true;
        vel.limit = 1.2f;
        vel.dampen = 0.12f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.12f, 1.15f), new Keyframe(1f, 0f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = TrailAssets.GetParticleMaterial(ClickEffects.DiamondTexture);
        var parentRenderer = parent.GetComponent<ParticleSystemRenderer>();
        if (parentRenderer != null)
        {
            r.sortingLayerID = parentRenderer.sortingLayerID;
            r.sortingOrder = parentRenderer.sortingOrder + 1;
        }
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    /// <summary>이펙트 안의 모든 파티클 / 라이트 색을 tint 로 바꿈 (알파는 유지)</summary>
    private static void Recolor(GameObject root, Color tint)
    {
        foreach (var p in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = p.main;
            main.startColor = Tint(main.startColor, tint);
            var col = p.colorOverLifetime;
            if (col.enabled) col.color = Tint(col.color, tint);
        }
        foreach (var l in root.GetComponentsInChildren<Light>(true))
            l.color = tint;
    }

    private static ParticleSystem.MinMaxGradient Tint(ParticleSystem.MinMaxGradient g, Color tint)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(Tint(g.color, tint));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(Tint(g.colorMin, tint), Tint(g.colorMax, tint));
            case ParticleSystemGradientMode.Gradient:
                return new ParticleSystem.MinMaxGradient(Tint(g.gradient, tint));
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(Tint(g.gradientMin, tint), Tint(g.gradientMax, tint));
            case ParticleSystemGradientMode.RandomColor:
                return new ParticleSystem.MinMaxGradient(Tint(g.gradient, tint)) { mode = ParticleSystemGradientMode.RandomColor };
        }
        return g;
    }

    private static Color Tint(Color c, Color tint) => new Color(tint.r, tint.g, tint.b, c.a);

    private static Gradient Tint(Gradient src, Color tint)
    {
        if (src == null) return null;
        var keys = src.colorKeys;
        for (int i = 0; i < keys.Length; i++) keys[i].color = tint;
        var g = new Gradient { mode = src.mode };
        g.SetKeys(keys, src.alphaKeys);
        return g;
    }
}
