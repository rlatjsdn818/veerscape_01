using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인스펙터 바인딩 기반 플레이어 공 커스터마이즈 창.
/// - slotTemplate(씬 안의 PlayerSkinSlot)을 데이터베이스 개수만큼 복제해서 목록 생성
///   (템플릿 자신은 첫 칸 = 기본 공으로 사용, 키바인딩 UI와 같은 방식)
/// - 슬롯 클릭 시 PlayerSkinManager 에 선택 저장 → 플레이어에 즉시 반영
/// </summary>
public class CustomizeUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("커스터마이즈 창 패널")]
    public GameObject customizePanel;
    [Tooltip("창 열기 버튼 (타이틀 화면 등)")]
    public Button openButton;
    [Tooltip("창 닫기 버튼")]
    public Button closeButton;

    [Header("Skin List")]
    [Tooltip("슬롯들이 나열될 부모 (Grid Layout Group + ScrollRect Content 권장)")]
    public Transform slotContainer;
    [Tooltip("씬 안의 슬롯 템플릿 (slotContainer 의 자식)")]
    public PlayerSkinSlot slotTemplate;

    [Header("Preview (Optional)")]
    [Tooltip("현재 선택된 공 미리보기 Image")]
    public Image previewImage;

    private readonly List<PlayerSkinSlot> slots = new List<PlayerSkinSlot>();
    private PlayerSkinManager subscribed;

    void Start()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        subscribed = PlayerSkinManager.Instance;
        if (subscribed != null) subscribed.OnSkinChanged += HandleSkinChanged;

        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart += Close;

        BuildList();

        if (customizePanel != null) customizePanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (subscribed != null) subscribed.OnSkinChanged -= HandleSkinChanged;
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart -= Close;
    }

    public void Open()
    {
        if (customizePanel == null) return;
        customizePanel.SetActive(true);
        RefreshSelection();
    }

    public void Close()
    {
        if (customizePanel != null) customizePanel.SetActive(false);
    }

    /// <summary>데이터베이스 내용으로 슬롯 목록을 다시 만듭니다.</summary>
    public void BuildList()
    {
        if (slotContainer == null || slotTemplate == null) return;
        var mgr = PlayerSkinManager.Instance;
        if (mgr == null || mgr.database == null) return;
        var db = mgr.database;

        // 이전에 복제한 슬롯 정리 (템플릿 제외)
        for (int i = slotContainer.childCount - 1; i >= 0; i--)
        {
            var child = slotContainer.GetChild(i);
            if (child.gameObject != slotTemplate.gameObject) Destroy(child.gameObject);
        }
        slots.Clear();

        // 첫 칸: 기본 공 (템플릿 자신)
        slotTemplate.gameObject.SetActive(true);
        slotTemplate.Setup(PlayerSkinDatabase.DefaultSkinId, db.defaultSprite, OnSlotClicked);
        slots.Add(slotTemplate);

        // 나머지: 커스터마이즈 스킨
        foreach (var entry in db.skins)
        {
            if (entry == null || entry.sprite == null || string.IsNullOrEmpty(entry.id)) continue;
            var slot = Instantiate(slotTemplate, slotContainer);
            slot.gameObject.SetActive(true);
            slot.Setup(entry.id, entry.sprite, OnSlotClicked);
            slots.Add(slot);
        }

        RefreshSelection();
    }

    private void OnSlotClicked(string id)
    {
        if (PlayerSkinManager.Instance != null) PlayerSkinManager.Instance.SelectSkin(id);
    }

    private void HandleSkinChanged(string id) => RefreshSelection();

    private void RefreshSelection()
    {
        var mgr = PlayerSkinManager.Instance;
        if (mgr == null) return;

        foreach (var slot in slots)
        {
            if (slot != null) slot.SetSelected(mgr.IsSelected(slot.SkinId));
        }

        if (previewImage != null)
        {
            previewImage.sprite = mgr.CurrentSprite;
            previewImage.preserveAspect = true;
        }

    }
}
