using UnityEngine;
using UnityEngine.UI;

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

    public void SetSelected(bool selected)
    {
        if (selectedMark != null) selectedMark.SetActive(selected);
        if (button != null) button.interactable = !selected;
    }
}
