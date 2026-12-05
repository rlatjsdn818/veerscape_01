using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 버튼 반응 연출.
/// - 마우스를 올리면 살짝 위로 올라감
/// - 누르면 어두워지면서 다시 제자리로 내려감 (떼면 원래 색으로)
/// 씬의 모든 Button 에 자동으로 붙습니다 (ButtonHoverAutoAttach). 직접 붙여서 값을 바꿔도 됩니다.
/// 레이아웃 그룹(그리드/세로 목록) 안의 버튼이나, 다른 스크립트가 색을 바꾸는 버튼에서도
/// 원래 위치/색을 매 프레임 다시 읽어서 그 위에 효과만 더합니다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("호버 시 올라가는 거리")]
    public float hoverLift = 10f;
    [Tooltip("누를 때 어두워지는 정도 (1 = 그대로, 0 = 검정)")]
    [Range(0f, 1f)] public float pressedBrightness = 0.65f;
    [Tooltip("움직임/색 변화 속도")]
    public float speed = 18f;

    private RectTransform rt;
    private Graphic graphic;
    private Selectable selectable;
    private bool hovered, pressed;
    private float lift, dark; // 현재 값 (부드럽게 따라감)

    // 마지막으로 이 스크립트가 넣은 값 (다른 코드/레이아웃이 바꿨는지 알아내기 위함)
    private Vector2 basePos, lastSetPos;
    private Color baseColor, lastSetColor;
    private bool posApplied, colorApplied;

    void Awake()
    {
        rt = (RectTransform)transform;
        selectable = GetComponent<Selectable>();
        graphic = selectable != null && selectable.targetGraphic != null ? selectable.targetGraphic : GetComponent<Graphic>();
    }

    void OnDisable()
    {
        // 패널이 꺼질 때 들뜬/어두운 상태로 남지 않도록 원상복구
        hovered = pressed = false;
        lift = dark = 0f;
        Restore();
    }

    private void Restore()
    {
        if (rt != null && posApplied && (rt.anchoredPosition - lastSetPos).sqrMagnitude <= 0.01f) rt.anchoredPosition = basePos;
        if (graphic != null && colorApplied && Approx(graphic.color, lastSetColor)) graphic.color = baseColor;
        posApplied = colorApplied = false;
    }

    private static bool Approx(Color a, Color b)
        => Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f && Mathf.Abs(a.b - b.b) < 0.003f && Mathf.Abs(a.a - b.a) < 0.003f;

    private bool Interactable => selectable == null || selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pressed = true; }
    public void OnPointerUp(PointerEventData e) => pressed = false;

    void LateUpdate()
    {
        bool active = Interactable;
        float targetLift = active && hovered && !pressed ? hoverLift : 0f;
        float targetDark = active && pressed ? 1f : 0f;

        float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        lift = Mathf.Lerp(lift, targetLift, k);
        dark = Mathf.Lerp(dark, targetDark, k);
        if (lift < 0.01f) lift = 0f;
        if (dark < 0.001f) dark = 0f;

        // 위치: 다른 곳(레이아웃 등)에서 바뀌었으면 그 값을 새 기준으로
        Vector2 cur = rt.anchoredPosition;
        if (!posApplied || (cur - lastSetPos).sqrMagnitude > 0.01f) basePos = cur; // 읽어온 값의 미세한 오차는 무시
        if (lift > 0f || posApplied)
        {
            lastSetPos = basePos + new Vector2(0f, lift);
            rt.anchoredPosition = lastSetPos;
            posApplied = lift > 0f;
            if (!posApplied) rt.anchoredPosition = basePos;
        }

        // 색: 다른 스크립트가 바꿨으면 그 색을 새 기준으로
        if (graphic != null)
        {
            Color c = graphic.color;
            if (!colorApplied || !Approx(c, lastSetColor)) baseColor = c;
            if (dark > 0f || colorApplied)
            {
                float b = Mathf.Lerp(1f, pressedBrightness, dark);
                lastSetColor = new Color(baseColor.r * b, baseColor.g * b, baseColor.b * b, baseColor.a);
                graphic.color = dark > 0f ? lastSetColor : baseColor;
                colorApplied = dark > 0f;
            }
        }
    }
}

/// <summary>
/// 씬에 있는 모든 Button(나중에 코드로 만들어지는 버튼 포함)에 ButtonHoverEffect 를 자동으로 붙입니다.
/// 씬에 따로 놓을 필요 없음.
/// </summary>
public class ButtonHoverAutoAttach : MonoBehaviour
{
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindAnyObjectByType<ButtonHoverAutoAttach>() != null) return;
        var go = new GameObject("ButtonHoverAutoAttach");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<ButtonHoverAutoAttach>();
    }

    void Update()
    {
        // 0.25초마다 새로 생긴 버튼 확인 (탭/슬롯/키 목록처럼 런타임에 만들어지는 버튼 대응)
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.25f;
        foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include))
        {
            if (b != null && b.GetComponent<ButtonHoverEffect>() == null)
                b.gameObject.AddComponent<ButtonHoverEffect>();
        }
    }
}
