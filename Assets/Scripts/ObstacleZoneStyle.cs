using UnityEngine;

/// <summary>
/// 지정한 단계(기본: VOID)에서 장애물을 단색 실루엣 + 테두리로 바꿔 배경 위에서 잘 보이게 합니다.
/// 바닥/천장(boundaryLayers)도 같은 색으로 채우고, 플레이 영역 쪽 가장자리에 테두리 선을 그립니다.
/// 다른 단계로 가거나 새 판을 시작하면 원래 모습으로 돌아갑니다.
/// GameManagers 등 씬 오브젝트에 하나 붙이고, Solid Color Shader 에 Veerscape/SpriteSolidColor 를 연결하세요.
/// </summary>
public class ObstacleZoneStyle : MonoBehaviour
{
    public static ObstacleZoneStyle Instance { get; private set; }

    [Tooltip("장애물을 실루엣으로 바꿀 단계 이름 (DifficultyConfig 의 zoneName)")]
    public string[] silhouetteZones = { "DISTORT", "VOID" };
    [Tooltip("장애물 채우기 색")]
    public Color fillColor = Color.black;
    [Tooltip("테두리 색")]
    public Color outlineColor = Color.white;
    [Tooltip("테두리 두께 (월드 단위)")]
    public float outlineWidth = 0.06f;
    [Header("Floor / Ceiling")]
    [Tooltip("바닥/천장까지 실루엣으로 바꿀 단계 이름 (Silhouette Zones 중에서)")]
    public string[] boundaryZones = { "VOID" };
    [Tooltip("같이 실루엣으로 바꿀 바닥/천장 레이어")]
    public ParallaxLayer[] boundaryLayers;
    [Tooltip("바닥/천장 가장자리 테두리 선 두께 (월드 단위)")]
    public float boundaryOutlineWidth = 0.06f;
    [Tooltip("바닥/천장 테두리 선의 Sorting Order (배경 산 레이어보다 앞, 장애물보다 뒤)")]
    public int boundaryEdgeSortingOrder = -1;

    [Header("Shader")]
    [Tooltip("Veerscape/SpriteSolidColor 셰이더 (빌드에 포함되도록 여기 연결)")]
    public Shader solidColorShader;

    public bool IsActive { get; private set; }

    private GameManager gm;
    private Material fillMaterial, outlineMaterial;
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
        if (fillMaterial != null) Destroy(fillMaterial);
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }

    private bool boundariesActive;

    private void HandleGameStart() => SetActive(false, false);

    private void HandleZoneChanged(string zoneName)
    {
        bool on = Contains(silhouetteZones, zoneName);
        SetActive(on, on && Contains(boundaryZones, zoneName));
    }

    private static bool Contains(string[] list, string zoneName)
    {
        if (list == null) return false;
        foreach (var z in list)
            if (string.Equals(z, zoneName, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private void SetActive(bool on, bool boundaries)
    {
        if (boundaries != boundariesActive)
        {
            boundariesActive = boundaries;
            if (boundaries) ApplyBoundaries(); else RemoveBoundaries();
        }

        if (on == IsActive) return;
        IsActive = on;
        if (gm == null) return;
        foreach (var o in gm.ActiveObstacles)
        {
            if (o == null) continue;
            if (on) Apply(o); else Remove(o);
        }
    }

    /// <summary>장애물 하나에 실루엣 적용 (새로 생성된 장애물은 Obstacle.Start 에서 호출)</summary>
    public void Apply(Obstacle obstacle)
    {
        if (obstacle == null || !EnsureMaterials()) return;
        var s = obstacle.GetComponent<ObstacleSilhouette>();
        if (s == null) s = obstacle.gameObject.AddComponent<ObstacleSilhouette>();
        s.Enable(fillMaterial, outlineMaterial, outlineWidth);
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
        if (boundaryLayers == null || !EnsureMaterials()) return;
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
                r.sharedMaterial = fillMaterial;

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
                er.sharedMaterial = outlineMaterial;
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

    private bool EnsureMaterials()
    {
        if (fillMaterial != null && outlineMaterial != null) return true;

        Shader shader = solidColorShader;
        if (shader == null) shader = Shader.Find("Veerscape/SpriteSolidColor");
        if (shader == null)
        {
            if (!warned) Debug.LogWarning("[ObstacleZoneStyle] Solid Color Shader 가 연결되지 않았습니다.");
            warned = true;
            return false;
        }

        fillMaterial = new Material(shader) { name = "ObstacleSilhouetteFill" };
        fillMaterial.SetColor("_FillColor", fillColor);
        outlineMaterial = new Material(shader) { name = "ObstacleSilhouetteOutline" };
        outlineMaterial.SetColor("_FillColor", outlineColor);
        return true;
    }
}
