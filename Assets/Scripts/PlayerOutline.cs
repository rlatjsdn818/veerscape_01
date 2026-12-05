using UnityEngine;

/// <summary>
/// 플레이어 공에 커스터마이즈에서 고른 색의 테두리(Outline)를 그립니다.
/// 공 스프라이트 복사본 8개를 사방으로 살짝 밀어 공 뒤에 깔아 만듭니다 (스킨이 바뀌어도 자동으로 따라감).
/// Player 오브젝트에 붙이고 Solid Color Shader 에 Veerscape/SpriteSolidColor 를 연결하세요.
/// </summary>
public class PlayerOutline : MonoBehaviour
{
    [Tooltip("테두리 두께 (월드 단위)")]
    public float outlineWidth = 0.05f;
    [Tooltip("Veerscape/SpriteSolidColor 셰이더 (빌드에 포함되도록 여기 연결)")]
    public Shader solidColorShader;
    [Tooltip("테두리를 그릴 공 SpriteRenderer (미할당 시 같은 오브젝트)")]
    public SpriteRenderer body;
    [Tooltip("비워두면 커스터마이즈에서 고른 테두리를 따라감. 값이 있으면 이 테두리로 고정 (타이틀 배경 공 등)")]
    public string fixedOutlineId;

    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private SpriteRenderer[] copies;
    private Material material;
    private Color color = Color.clear;

    void Start()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (body == null) { enabled = false; return; }

        Shader shader = solidColorShader != null ? solidColorShader : Shader.Find("Veerscape/SpriteSolidColor");
        if (shader == null)
        {
            Debug.LogWarning("[PlayerOutline] Solid Color Shader 가 연결되지 않았습니다.");
            enabled = false;
            return;
        }
        material = new Material(shader) { name = "PlayerOutline" };

        copies = new SpriteRenderer[Directions.Length];
        for (int i = 0; i < Directions.Length; i++)
        {
            var go = new GameObject("PlayerOutline");
            go.layer = gameObject.layer;
            go.transform.SetParent(body.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            copies[i] = r;
        }

        if (!string.IsNullOrEmpty(fixedOutlineId))
        {
            HandleChanged(fixedOutlineId);
            return;
        }
        PlayerOutlineManager.OnOutlineChanged += HandleChanged;
        HandleChanged(PlayerOutlineManager.CurrentId);
    }

    void OnDestroy()
    {
        PlayerOutlineManager.OnOutlineChanged -= HandleChanged;
        if (material != null) Destroy(material);
    }

    private void HandleChanged(string id)
    {
        color = PlayerOutlines.GetColor(id);
        if (material != null) material.SetColor("_FillColor", new Color(color.r, color.g, color.b, 1f));
    }

    void LateUpdate()
    {
        if (copies == null || body == null) return;

        bool show = color.a > 0f && body.enabled && body.sprite != null;
        Vector3 ls = body.transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));

        for (int i = 0; i < copies.Length; i++)
        {
            var r = copies[i];
            if (r == null) continue;
            r.enabled = show;
            if (!show) continue;

            r.sprite = body.sprite;
            // 테두리 셰이더는 SpriteRenderer 의 flip 을 반영하지 않으므로, 뒤집기는 스케일로 처리
            r.flipX = false;
            r.flipY = false;
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder - 1;   // 공 바로 뒤
            r.color = new Color(1f, 1f, 1f, body.color.a);

            Vector2 d = Directions[i] * outlineWidth;
            r.transform.localPosition = new Vector3(d.x / sx, d.y / sy, 0f);
            r.transform.localRotation = Quaternion.identity;
            r.transform.localScale = new Vector3(body.flipX ? -1f : 1f, body.flipY ? -1f : 1f, 1f);
        }
    }
}
