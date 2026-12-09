using UnityEngine;

/// <summary>
/// 패럴랙스 배경 레이어.
/// SpriteRenderer가 붙은 오브젝트에 이 컴포넌트를 추가하면,
/// 자동으로 타일링 복제본을 만들어 끊김 없이 무한 스크롤합니다.
///
/// [사용법]
/// 1. 빈 오브젝트 또는 Sprite 오브젝트를 만든다.
/// 2. SpriteRenderer에 원하는 PNG 스프라이트를 할당한다.
///    (Sprite의 Wrap Mode를 Repeat로 설정하면 더 깔끔합니다)
/// 3. 이 스크립트를 Add Component로 추가한다.
/// 4. Inspector에서 speedMultiplier를 조절한다.
///    - 0.1 = 아주 먼 배경 (느리게 움직임)
///    - 0.5 = 중간 거리
///    - 1.0 = 게임 속도와 동일
/// 5. 타이틀 화면에서도 움직이게 하려면 scrollOnTitle을 체크한다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    public enum LayerDepth
    {
        Custom,
        Layer1_Foreground, // 앞쪽 (빠름)
        Layer2_Midground,  // 중간
        Layer3_Background, // 뒤쪽 (느림)
        Layer4_Sky         // 하늘 (카메라와 똑같이 이동)
    }

    [Header("Easy Layer Setup")]
    [Tooltip("원하는 층수를 선택하면 속도와 렌더링 순서가 자동으로 세팅됩니다.")]
    public LayerDepth presetLayer = LayerDepth.Custom;

    [Header("Parallax Settings")]
    [Tooltip("스크롤 속도 배율. 0에 가까울수록 먼 배경(느림), 1에 가까울수록 가까운 배경(빠름)")]
    [Range(0.0f, 1.5f)]
    public float speedMultiplier = 0.5f;

    [Header("Sorting & Tuning")]
    [Tooltip("Sorting Order를 직접 지정합니다. 낮을수록 뒤에 그려집니다 (예: -10)")]
    public int sortingOrder = -5;
    
    [Tooltip("타일 사이에 미세한 틈(Gap)이 보인다면 이 값을 약간 올려주세요 (예: 0.02)")]
    public float overlapCorrection = 0.02f;

    [Tooltip("이웃 타일을 좌우 반전해서 이어 붙임 → 이미지 양끝이 안 맞아도 이음매가 자연스럽게 이어짐")]
    public bool mirrorTiles = true;

    private SpriteRenderer sr;
    private SpriteRenderer cloneRenderer;
    private Color baseColor = Color.white;
    private float spriteWidth;
    private Sprite originalSprite;
    private float spriteYOffset; // 스프라이트 교체 시 바닥선 맞춤용 Y 보정

    // 타일링을 위한 복제본
    private Transform tileA;
    private Transform tileB;

    // 초기 위치 저장 (리셋용)
    private Vector3 initialPosition;

    // 상태 변화 감지용
    private GameManager.GameState lastKnownState = GameManager.GameState.Title;

    void OnValidate()
    {
        // 프리셋을 선택하면 자동으로 값 세팅
        if (presetLayer != LayerDepth.Custom)
        {
            switch (presetLayer)
            {
                case LayerDepth.Layer1_Foreground:
                    speedMultiplier = 0.8f;
                    sortingOrder = -1;
                    break;
                case LayerDepth.Layer2_Midground:
                    speedMultiplier = 0.5f;
                    sortingOrder = -2;
                    break;
                case LayerDepth.Layer3_Background:
                    speedMultiplier = 0.2f;
                    sortingOrder = -3;
                    break;
                case LayerDepth.Layer4_Sky:
                    speedMultiplier = 0.0f;
                    sortingOrder = -5;
                    break;
            }
        }
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        baseColor = sr.color;

        if (sr.sprite == null)
        {
            Debug.LogWarning($"[ParallaxLayer] '{gameObject.name}'에 스프라이트가 할당되지 않았습니다. 인스펙터에서 SpriteRenderer의 Sprite를 설정해주세요.");
            enabled = false;
            return;
        }

        // 초기 위치 기억
        initialPosition = transform.position;
        originalSprite = sr.sprite;

        // 스프라이트의 월드 기준 가로 길이 계산
        spriteWidth = (sr.sprite.bounds.size.x * transform.localScale.x) - overlapCorrection;

        SetupTiling();
    }

    void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStart += ResetTiles;
        }
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStart -= ResetTiles;
        }
    }

    /// <summary>
    /// 타일을 초기 위치로 되돌립니다.
    /// </summary>
    public void ResetTiles()
    {
        if (tileA != null)
        {
            tileA.position = initialPosition;
        }
        if (tileB != null)
        {
            tileB.position = new Vector3(
                initialPosition.x + spriteWidth,
                initialPosition.y,
                initialPosition.z
            );
        }
    }

    /// <summary>
    /// 원본 + 복제본 1개를 나란히 배치하여 무한 루프 타일링 구성
    /// </summary>
    void SetupTiling()
    {
        tileA = transform;

        GameObject clone = new GameObject(gameObject.name + "_Tile");
        clone.transform.SetParent(transform.parent);
        clone.transform.position = new Vector3(
            transform.position.x + spriteWidth,
            transform.position.y,
            transform.position.z
        );
        clone.transform.localScale = transform.localScale;

        SpriteRenderer cloneSR = clone.AddComponent<SpriteRenderer>();
        cloneSR.sprite = sr.sprite;
        cloneSR.color = sr.color;
        cloneSR.sortingOrder = sortingOrder;
        cloneSR.sortingLayerName = sr.sortingLayerName;
        cloneSR.drawMode = sr.drawMode;
        cloneSR.flipX = mirrorTiles ? !sr.flipX : sr.flipX; // 반전 타일: A | 거울A | A | 거울A ...
        cloneSR.flipY = sr.flipY;

        tileB = clone.transform;
        cloneRenderer = cloneSR;
    }

    /// <summary>
    /// 단계 연출용 색 적용. 원래 색에 곱해집니다 (흰색 = 원래 색).
    /// </summary>
    public void SetTint(Color multiplier)
    {
        if (sr == null) return;
        Color c = baseColor * multiplier;
        c.a = baseColor.a * multiplier.a; // 알파 = 레이어 투명도 배율 (배경 교체 시 페이드)
        sr.color = c;
        if (cloneRenderer != null) cloneRenderer.color = c;
    }

    /// <summary>이 레이어가 그리는 SpriteRenderer 들 (원본 + 타일 복제본)</summary>
    public SpriteRenderer[] GetRenderers()
    {
        if (sr == null) return new SpriteRenderer[0];
        return cloneRenderer != null ? new[] { sr, cloneRenderer } : new[] { sr };
    }

    /// <summary>
    /// 단계 연출용 스프라이트 교체 (null = 원래 스프라이트).
    /// 원래 스프라이트와 아랫변이 같은 높이에 오도록 위치를 보정합니다.
    /// </summary>
    public void SetSpriteOverride(Sprite sprite)
    {
        if (sr == null || originalSprite == null) return;
        Sprite target = sprite != null ? sprite : originalSprite;
        if (sr.sprite == target) return;

        sr.sprite = target;
        if (cloneRenderer != null) cloneRenderer.sprite = target;

        // 아랫변 맞춤
        float newOffset = (originalSprite.bounds.min.y - target.bounds.min.y) * transform.localScale.y;
        float dy = newOffset - spriteYOffset;
        spriteYOffset = newOffset;
        initialPosition.y += dy;
        if (tileA != null) tileA.position += Vector3.up * dy;
        if (tileB != null) tileB.position += Vector3.up * dy;

        // 가로 길이가 다르면 타일 간격 재계산
        float newWidth = (target.bounds.size.x * transform.localScale.x) - overlapCorrection;
        if (!Mathf.Approximately(newWidth, spriteWidth) && tileA != null && tileB != null)
        {
            spriteWidth = newWidth;
            Transform left = tileA.position.x <= tileB.position.x ? tileA : tileB;
            Transform right = left == tileA ? tileB : tileA;
            right.position = new Vector3(left.position.x + spriteWidth, right.position.y, right.position.z);
        }
    }

    void Update()
    {
        // 상태 변화 감지: 타이틀로 돌아오면 즉시 타일 리셋
        if (GameManager.Instance != null)
        {
            var currentState = GameManager.Instance.CurrentState;
            if (currentState == GameManager.GameState.Title && lastKnownState != GameManager.GameState.Title)
            {
                ResetTiles();
            }
            lastKnownState = currentState;

            // 플레이어 등장(Entrance) 중에는 배경 완전히 정지
            if (GameManager.Instance.IsPlayerEntering) return;
        }

        float scrollSpeed = GetCurrentScrollSpeed();
        if (scrollSpeed <= 0f) return;

        float camX = Camera.main != null ? Camera.main.transform.position.x : 0f;

        float moveAmount = scrollSpeed * (1f - speedMultiplier) * Time.deltaTime;

        tileA.position += Vector3.right * moveAmount;
        tileB.position += Vector3.right * moveAmount;

        if (tileA.position.x < camX - spriteWidth)
        {
            tileA.position = new Vector3(
                tileB.position.x + spriteWidth,
                tileA.position.y,
                tileA.position.z
            );
        }

        if (tileB.position.x < camX - spriteWidth)
        {
            tileB.position = new Vector3(
                tileA.position.x + spriteWidth,
                tileB.position.y,
                tileB.position.z
            );
        }
    }

    float GetCurrentScrollSpeed()
    {
        if (GameManager.Instance == null) return 0f;

        if (GameManager.Instance.CurrentState == GameManager.GameState.Playing)
        {
            return GameManager.Instance.CurrentScrollSpeed;
        }

        return 0f;
    }
}
