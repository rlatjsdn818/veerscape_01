using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 메인화면의 "How to Play" 창.
/// 페이지(그림 + 설명) 여러 장을 Prev / Next 로 넘겨 봅니다.
/// 페이지 오브젝트와 버튼은 씬(HowToPlayPanel)에서 연결하고, 내용은 각 페이지의 텍스트/이미지를 에디터에서 고치면 됩니다.
/// GameManagers 에 붙이세요.
/// </summary>
public class HowToPlayUI : MonoBehaviour
{
    [Header("Panel")]
    public GameObject panel;
    public Button openButton;
    public Button closeButton;

    [Header("Pages")]
    [Tooltip("순서대로 보여줄 페이지 오브젝트 (한 번에 하나만 켜짐)")]
    public GameObject[] pages;
    public Button prevButton;
    public Button nextButton;
    [Tooltip("\"1 / 4\" 처럼 현재 페이지를 표시할 텍스트 (선택)")]
    public TMP_Text pageLabel;

    private int index;

    void Start()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (prevButton != null) prevButton.onClick.AddListener(() => Show(index - 1));
        if (nextButton != null) nextButton.onClick.AddListener(() => Show(index + 1));
        if (panel != null) panel.SetActive(false);
    }

    void Update()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
        else if (Input.GetKeyDown(KeyCode.LeftArrow)) Show(index - 1);
        else if (Input.GetKeyDown(KeyCode.RightArrow)) Show(index + 1);
    }

    public void Open()
    {
        if (panel == null) return;
        Show(0);
        if (UIManager.Instance != null) UIManager.Instance.ShowOverlay(panel);
        else panel.SetActive(true);
    }

    public void Close()
    {
        if (panel == null || !panel.activeSelf) return;
        if (UIManager.Instance != null) UIManager.Instance.HideOverlay(panel);
        else panel.SetActive(false);
    }

    private void Show(int i)
    {
        if (pages == null || pages.Length == 0) return;
        index = Mathf.Clamp(i, 0, pages.Length - 1);
        for (int p = 0; p < pages.Length; p++)
            if (pages[p] != null) pages[p].SetActive(p == index);
        if (prevButton != null) prevButton.interactable = index > 0;
        if (nextButton != null) nextButton.interactable = index < pages.Length - 1;
        if (pageLabel != null) pageLabel.text = $"{index + 1} / {pages.Length}";
    }
}
