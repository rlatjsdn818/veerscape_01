using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 커스터마이즈 창의 스킨 한 칸.
/// 씬 안의 템플릿 오브젝트(버튼)에 붙이고 하위 요소를 인스펙터에서 연결하세요.
/// </summary>
public class PlayerSkinSlot : MonoBehaviour
{
    [Tooltip("클릭 버튼 (미할당 시 같은 오브젝트의 Button)")]
    public Button button;
    [Tooltip("공 스프라이트를 보여줄 Image")]
    public Image icon;
    [Tooltip("선택됨 표시 (테두리/체크 등, 선택사항)")]
    public GameObject selectedMark;

    [Header("Shop (Optional)")]
    [Tooltip("가격 / 구매 확인 문구 텍스트")]
    public TMP_Text priceText;
    [Tooltip("잠김 표시 (어둡게 덮는 이미지 등)")]
    public GameObject lockedOverlay;

    public string SkinId { get; private set; }

    public void Setup(string id, Sprite sprite, System.Action<string> onClick)
    {
        SkinId = id;
        if (button == null) button = GetComponent<Button>();

        if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.preserveAspect = true;
        }

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke(SkinId));
        }
    }

    /// <summary>
    /// 상점 상태 표시. message 가 비어 있으면 가격을 표시합니다.
    /// </summary>
    public void SetShopState(bool locked, int price, string message)
    {
        if (priceText == null && locked) priceText = CreatePriceText();
        if (lockedOverlay != null) lockedOverlay.SetActive(locked);
        if (priceText != null)
        {
            priceText.gameObject.SetActive(locked);
            priceText.text = string.IsNullOrEmpty(message) ? price.ToString() : message;
        }
        if (icon != null) icon.color = locked ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
    }

    /// <summary>
    /// 소모형 아이템 칸 표시. 문구는 항상 보이고, dim 이면 아이콘을 흐리게.
    /// </summary>
    public void SetItemState(bool dim, string text)
    {
        if (priceText == null) priceText = CreatePriceText();
        if (lockedOverlay != null) lockedOverlay.SetActive(false);
        priceText.gameObject.SetActive(true);
        priceText.text = text;
        if (icon != null) icon.color = dim ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
    }

    /// <summary>가격 텍스트가 연결되어 있지 않으면 슬롯 아래쪽에 자동 생성</summary>
    private TMP_Text CreatePriceText()
    {
        var go = new GameObject("PriceText", typeof(RectTransform));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, 48f);
        rt.anchoredPosition = new Vector2(0f, 8f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        var fontSource = GetComponentInParent<Canvas>(true) != null
            ? GetComponentInParent<Canvas>(true).GetComponentInChildren<TMP_Text>(true) : null;
        if (fontSource != null && fontSource != tmp) tmp.font = fontSource.font;
        tmp.fontSize = 30;
        tmp.enableAutoSizing = true;   // 긴 문구(NOT ENOUGH 등)는 칸에 맞게 축소
        tmp.fontSizeMin = 14;
        tmp.fontSizeMax = 30;
        tmp.margin = new Vector4(8f, 0f, 8f, 0f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.2f, 0.2f, 0.2f, 1f);
        tmp.raycastTarget = false;
        return tmp;
    }

    public void SetSelected(bool selected)
    {
        if (selectedMark != null) selectedMark.SetActive(selected);
        if (button != null) button.interactable = !selected;
    }
}
