using UnityEngine;

/// <summary>
/// 단계별로 장애물 겉모습을 바꿉니다. (판정/모양은 그대로, 그리는 방식만 바뀜)
/// - Zone Styles: 단계마다 채우기 색(단색 또는 원래 명암을 살린 두 색), 테두리, 색 어긋남, 떨림, 반짝임을 따로 지정
/// - Silhouette Zones: Zone Styles 에 없는 단계는 아래 기본 실루엣으로 처리
/// 지정한 단계(기본: VOID)에서 장애물을 단색 실루엣 + 테두리로 바꿔 배경 위에서 잘 보이게 합니다.
/// 바닥/천장(boundaryLayers)도 같은 색으로 채우고, 플레이 영역 쪽 가장자리에 테두리 선을 그립니다.
/// 다른 단계로 가거나 새 판을 시작하면 원래 모습으로 돌아갑니다.
/// GameManagers 등 씬 오브젝트에 하나 붙이고, Solid Color Shader 에 Veerscape/SpriteSolidColor 를 연결하세요.
/// </summary>
public class ObstacleZoneStyle : MonoBehaviour
{
    public static ObstacleZoneStyle Instance { get; private set; }

    [System.Serializable]
    public class SpriteSwap
    {
        public Sprite from;
        public Sprite to;
    }

    [System.Serializable]
    public class ZoneStyle
    {
        public string zoneName;
        [Tooltip("켜면 원래 그림의 명암을 살려 Fill Color(어두운 쪽) ~ Fill Light Color(밝은 쪽)로 칠함. 끄면 Fill Color 단색")]
        public bool gradientFill;
        [Tooltip("채우기 색 (명암 모드에서는 어두운 쪽). 알파 = 투명도")]
        public Color fillColor = Color.black;
        [Tooltip("명암 모드에서 밝은 쪽 색")]
        public Color fillLightColor = Color.white;
        public Color outlineColor = Color.white;
        public float outlineWidth = 0.06f;
        [Tooltip("바닥/천장도 같은 색으로 바꿀지")]
        public bool includeBoundaries;
        [Header("Effects")]
        [Tooltip("색 어긋남(RGB 분리) 거리. 0 = 끔")]
        public float splitOffset;
        public Color splitColorA = new Color(1f, 0.1f, 0.2f, 0.8f);
        public Color splitColorB = new Color(0.1f, 0.9f, 1f, 0.8f);
        [Tooltip("테두리/색 어긋남이 덜덜 떨리는 정도 (월드 단위). 0 = 끔. 실제 판정은 안 움직임")]
        public float jitter;
        [Tooltip("테두리가 일렁이고 가끔 번쩍이는 정도 (0~1)")]
        [Range(0f, 1f)] public float shimmer;
        [Tooltip("테두리 색이 무지개로 바뀌는 속도 (초당 바퀴 수). 0 = 끔")]
        public float rainbowSpeed;

        [Header("Original Look")]
        [Tooltip("켜면 장애물을 단색으로 칠하지 않고 그림 그대로 보여줌 (테두리만 덧붙임). 바닥/천장은 Fill Color 로 칠함")]
        public bool keepOriginalFill;
        [Tooltip("이 단계에서 장애물 그림을 바꿔 끼움 (예: spike02 → spike02_gore)")]
        public SpriteSwap[] spriteSwaps;

        [System.NonSerialized] public Material fillMat, outlineMat, splitMatA, splitMatB;
    }

    [Tooltip("단계별 장애물 스타일 (여기 있는 단계가 Silhouette Zones 보다 우선)")]
    public ZoneStyle[] zoneStyles =
    {
        new ZoneStyle { zoneName = "FRACTURE", gradientFill = true,
            fillColor = new Color(0.32f, 0.24f, 0.58f, 0.88f), fillLightColor = new Color(0.86f, 0.82f, 1f, 1f),
            outlineColor = new Color(0.96f, 0.92f, 1f, 1f), outlineWidth = 0.05f, shimmer = 0.7f },
        new ZoneStyle { zoneName = "INVERSION",
            fillColor = new Color(0.95f, 0.95f, 0.95f, 1f), outlineColor = Color.black, outlineWidth = 0.06f },
        new ZoneStyle { zoneName = "DISTORTION",
            fillColor = Color.black, outlineColor = new Color(0.95f, 0.12f, 0.15f, 1f), outlineWidth = 0.05f,
            includeBoundaries = true, splitOffset = 0.08f, jitter = 0.03f },
        new ZoneStyle { zoneName = "REALIZATION", gradientFill = true,
            fillColor = new Color(0.1f, 0.1f, 0.11f, 1f), fillLightColor = new Color(0.6f, 0.6f, 0.62f, 1f),
            outlineColor = new Color(0.06f, 0.06f, 0.06f, 1f), outlineWidth = 0.035f },
        new ZoneStyle { zoneName = "UTOPIA",
            fillColor = Color.black, outlineColor = Color.white, outlineWidth = 0.06f,
            includeBoundaries = true, rainbowSpeed = 2f },
    };

    [Tooltip("장애물을 실루엣으로 바꿀 단계 이름 (DifficultyConfig 의 zoneName)")]
    public string[] silhouetteZones = { "DISTORTION", "UTOPIA" };
    [Tooltip("장애물 채우기 색")]
    public Color fillColor = Color.black;
    [Tooltip("테두리 색")]
    public Color outlineColor = Color.white;
    [Tooltip("테두리 두께 (월드 단위)")]
    public float outlineWidth = 0.06f;
    [Header("Floor / Ceiling")]
    [Tooltip("바닥/천장까지 실루엣으로 바꿀 단계 이름 (Silhouette Zones 중에서)")]
    public string[] boundaryZones = { "UTOPIA" };
    [Tooltip("같이 실루엣으로 바꿀 바닥/천장 레이어")]
    public ParallaxLayer[] boundaryLayers;
    [Tooltip("바닥/천장 가장자리 테두리 선 두께 (월드 단위)")]
    public float boundaryOutlineWidth = 0.06f;
    [Tooltip("바닥/천장 테두리 선의 Sorting Order (배경 산 레이어보다 앞, 장애물보다 뒤)")]
    public int boundaryEdgeSortingOrder = -1;

    [Header("Shader")]
    [Tooltip("Veerscape/SpriteSolidColor 셰이더 (빌드에 포함되도록 여기 연결)")]
    public Shader solidColorShader;
    [Tooltip("Veerscape/SpriteGradientFill 셰이더 (명암 모드용, 빌드에 포함되도록 여기 연결)")]
    public Shader gradientShader;

    public bool IsActive => current != null;

    private ZoneStyle current;
    private ZoneStyle legacyStyle; // Silhouette Zones 용 기본 스타일

    private GameManager gm;
    private bool warned;

    private const string BoundaryEdgeName = "BoundaryEdge";
    private readonly System.Collections.Generic.List<(SpriteRenderer r, Material original, GameObject edge)> boundaryState
        = new System.Collections.Generic.List<(SpriteRenderer, Material, GameObject)>();

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnZoneChanged += HandleZoneChanged;
            gm.OnGameStart += HandleGameStart;
        }
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnZoneChanged -= HandleZoneChanged;
            gm.OnGameStart -= HandleGameStart;
        }
        if (Instance == this) Instance = null;
        DestroyMats(legacyStyle);
        if (zoneStyles != null) foreach (var s in zoneStyles) DestroyMats(s);
    }

    private static void DestroyMats(ZoneStyle s)
    {
        if (s == null) return;
        if (s.fillMat != null) Destroy(s.fillMat);
        if (s.outlineMat != null) Destroy(s.outlineMat);
        if (s.splitMatA != null) Destroy(s.splitMatA);
        if (s.splitMatB != null) Destroy(s.splitMatB);
    }

    private bool boundariesActive;

    private void HandleGameStart() => SetStyle(null, false);

    void Update()
    {
        // 무지개 테두리: 같은 스타일의 장애물/바닥 테두리가 모두 이 재질을 같이 쓰므로 재질 색만 바꾸면 됨
        if (current == null || current.rainbowSpeed <= 0f || current.outlineMat == null) return;
        float h = Mathf.Repeat(Time.time * current.rainbowSpeed, 1f);
        current.outlineMat.SetColor("_FillColor", Color.HSVToRGB(h, 1f, 1f));
    }

    private void HandleZoneChanged(string zoneName)
    {
        if (zoneStyles != null)
            foreach (var s in zoneStyles)
                if (s != null && string.Equals(s.zoneName, zoneName, System.StringComparison.OrdinalIgnoreCase))
                {
                    SetStyle(s, s.includeBoundaries);
                    return;
                }

        if (Contains(silhouetteZones, zoneName))
        {
            if (legacyStyle == null) legacyStyle = new ZoneStyle();
            legacyStyle.zoneName = zoneName;
            legacyStyle.fillColor = fillColor;
            legacyStyle.outlineColor = outlineColor;
            legacyStyle.outlineWidth = outlineWidth;
            SetStyle(legacyStyle, Contains(boundaryZones, zoneName));
        }
        else SetStyle(null, false);
    }

    private static bool Contains(string[] list, string zoneName)
    {
        if (list == null) return false;
        foreach (var z in list)
            if (string.Equals(z, zoneName, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private void SetStyle(ZoneStyle style, bool boundaries)
    {
        if (style != null && !EnsureMaterials(style)) { style = null; boundaries = false; }
        bool styleChanged = style != current;
        current = style;

        if (boundaries != boundariesActive || (boundaries && styleChanged))
        {
            boundariesActive = boundaries;
            if (boundaries) ApplyBoundaries(); else RemoveBoundaries();
        }

        if (!styleChanged || gm == null) return;
        foreach (var o in gm.ActiveObstacles)
        {
            if (o == null) continue;
            if (current != null) Apply(o); else Remove(o);
        }
    }

    /// <summary>장애물 하나에 현재 단계 스타일 적용 (새로 생성된 장애물은 Obstacle.Start 에서 호출)</summary>
    public void Apply(Obstacle obstacle)
    {
        if (obstacle == null || current == null) return;
        var s = obstacle.GetComponent<ObstacleSilhouette>();
        if (s == null) s = obstacle.gameObject.AddComponent<ObstacleSilhouette>();
        s.Enable(current);
    }

    public void Remove(Obstacle obstacle)
    {
        if (obstacle == null) return;
        var s = obstacle.GetComponent<ObstacleSilhouette>();
        if (s != null) s.Disable();
    }

    /// <summary>바닥/천장: 단색으로 채우고 화면 안쪽 가장자리에 테두리 선 추가</summary>
    private void ApplyBoundaries()
    {
        if (boundaryLayers == null || current == null) return;
        RemoveBoundaries();

        Camera cam = Camera.main;
        float centerY = cam != null ? cam.transform.position.y : 0f;

        foreach (var layer in boundaryLayers)
        {
            if (layer == null) continue;
            foreach (var r in layer.GetRenderers())
            {
                if (r == null || r.sprite == null) continue;

                var original = r.sharedMaterial;
                r.sharedMaterial = current.fillMat;

                // 화면 중앙 쪽 가장자리 (바닥이면 위쪽, 천장이면 아래쪽)
                Bounds lb = r.sprite.bounds;
                bool isFloor = r.bounds.center.y < centerY;
                float scaleY = Mathf.Max(0.0001f, Mathf.Abs(r.transform.lossyScale.y));
                float lineLocal = boundaryOutlineWidth / scaleY;
                float edgeLocal = isFloor ? lb.max.y : lb.min.y;
                float lineCenter = isFloor ? edgeLocal - lineLocal * 0.5f : edgeLocal + lineLocal * 0.5f;

                var edge = new GameObject(BoundaryEdgeName);
                edge.layer = r.gameObject.layer;
                edge.transform.SetParent(r.transform, false);
                edge.transform.localPosition = new Vector3(lb.center.x, lineCenter, 0f);
                edge.transform.localScale = new Vector3(1f, lineLocal / Mathf.Max(0.0001f, lb.size.y), 1f);
                var er = edge.AddComponent<SpriteRenderer>();
                er.sprite = r.sprite;
                er.sharedMaterial = current.outlineMat;
                er.sortingLayerID = r.sortingLayerID;
                er.sortingOrder = Mathf.Max(r.sortingOrder + 1, boundaryEdgeSortingOrder);

                boundaryState.Add((r, original, edge));
            }
        }
    }

    private void RemoveBoundaries()
    {
        foreach (var (r, original, edge) in boundaryState)
        {
            if (r != null) r.sharedMaterial = original;
            if (edge != null) Destroy(edge);
        }
        boundaryState.Clear();
    }

    private bool EnsureMaterials(ZoneStyle s)
    {
        if (s.fillMat != null && s.outlineMat != null) return true;

        Shader solid = solidColorShader != null ? solidColorShader : Shader.Find("Veerscape/SpriteSolidColor");
        Shader grad = gradientShader != null ? gradientShader : Shader.Find("Veerscape/SpriteGradientFill");
        if (solid == null || (s.gradientFill && grad == null))
        {
            if (!warned) Debug.LogWarning("[ObstacleZoneStyle] Solid Color / Gradient Shader 가 연결되지 않았습니다.");
            warned = true;
            return false;
        }

        if (s.gradientFill)
        {
            s.fillMat = new Material(grad) { name = "ObstacleStyleFill_" + s.zoneName };
            s.fillMat.SetColor("_FillColor", s.fillColor);
            s.fillMat.SetColor("_LightColor", s.fillLightColor);
        }
        else
        {
            s.fillMat = MakeSolid(solid, s.fillColor, "Fill_" + s.zoneName);
        }
        s.outlineMat = MakeSolid(solid, s.outlineColor, "Outline_" + s.zoneName);
        if (s.splitOffset > 0f)
        {
            s.splitMatA = MakeSolid(solid, s.splitColorA, "SplitA_" + s.zoneName);
            s.splitMatB = MakeSolid(solid, s.splitColorB, "SplitB_" + s.zoneName);
        }
        return true;
    }

    private static Material MakeSolid(Shader shader, Color c, string name)
    {
        var m = new Material(shader) { name = "ObstacleStyle" + name };
        m.SetColor("_FillColor", c);
        return m;
    }
}
