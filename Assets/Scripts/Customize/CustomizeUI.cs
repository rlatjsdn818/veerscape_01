using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 인스펙터 바인딩 기반 플레이어 커스터마이즈 창.
/// - 상단 탭: BALL (공 스킨) / TRAIL (트레일 스타일). 탭 버튼은 런타임에 자동 생성됩니다.
/// - slotTemplate(씬 안의 PlayerSkinSlot)을 항목 개수만큼 복제해서 목록 생성
///   (템플릿 자신은 첫 칸으로 사용, 키바인딩 UI와 같은 방식)
/// - 슬롯 클릭 시 선택 저장 → 플레이어에 즉시 반영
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
    [Tooltip("현재 선택된 공 / 트레일 미리보기 Image")]
    public Image previewImage;

    [Header("Tabs (자동 생성)")]
    public string ballTabLabel = "BALL";
    public string trailTabLabel = "TRAIL";
    public Vector2 tabSize = new Vector2(220f, 70f);

    private enum Tab { Ball, Trail }
    private Tab currentTab = Tab.Ball;

    private readonly List<PlayerSkinSlot> slots = new List<PlayerSkinSlot>();
    private PlayerSkinManager subscribed;

    private Button ballTabButton, trailTabButton;
    private ScrollRect listScroll;
    private TMP_FontAsset uiFont;

    void Start()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        subscribed = PlayerSkinManager.Instance;
        if (subscribed != null) subscribed.OnSkinChanged += HandleSkinChanged;
        TrailStyleManager.OnStyleChanged += HandleTrailChanged;

        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart += Close;

        if (slotContainer != null) listScroll = slotContainer.GetComponentInParent<ScrollRect>(true);
        uiFont = FindUIFont();
        CreateTabs();

        BuildList();

        if (customizePanel != null) customizePanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (subscribed != null) subscribed.OnSkinChanged -= HandleSkinChanged;
        TrailStyleManager.OnStyleChanged -= HandleTrailChanged;
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart -= Close;
    }

    public void Open()
    {
        if (customizePanel == null) return;
        // 타이틀 등 다른 패널은 숨기고 커스터마이즈 창만 표시
        if (UIManager.Instance != null) UIManager.Instance.ShowOverlay(customizePanel);
        else customizePanel.SetActive(true);
        RefreshSelection();
    }

    public void Close()
    {
        if (customizePanel == null || !customizePanel.activeSelf) return;
        // 열기 전에 보이던 패널(타이틀 등) 복원
        if (UIManager.Instance != null) UIManager.Instance.HideOverlay(customizePanel);
        else customizePanel.SetActive(false);
    }

    // ───────────────────────────── 탭 ─────────────────────────────

    public void ShowBallTab() => SwitchTab(Tab.Ball);
    public void ShowTrailTab() => SwitchTab(Tab.Trail);

    private void SwitchTab(Tab tab)
    {
        if (currentTab == tab) return;
        currentTab = tab;
        BuildList();
        if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;
    }

    /// <summary>목록(스크롤뷰) 바로 위에 BALL / TRAIL 탭을 만들고, 그만큼 목록 높이를 줄입니다.</summary>
    private void CreateTabs()
    {
        RectTransform listRT = listScroll != null ? listScroll.transform as RectTransform : null;
        if (listRT == null || listRT.parent == null) return;

        float gap = 16f;
        float shrink = tabSize.y + gap;

        // 목록 윗부분을 탭 높이만큼 내림 (아래쪽 위치는 유지)
        Vector2 size = listRT.sizeDelta;
        Vector2 pos = listRT.anchoredPosition;
        float oldTop = pos.y + size.y * (1f - listRT.pivot.y);
        float left = pos.x - size.x * listRT.pivot.x;
        listRT.sizeDelta = new Vector2(size.x, size.y - shrink);
        listRT.anchoredPosition = new Vector2(pos.x, pos.y - shrink * listRT.pivot.y);

        Image styleSource = closeButton != null ? closeButton.image : null;

        ballTabButton = CreateTabButton("BallTab", ballTabLabel, listRT, styleSource,
            new Vector2(left + tabSize.x * 0.5f, oldTop - tabSize.y * 0.5f));
        trailTabButton = CreateTabButton("TrailTab", trailTabLabel, listRT, styleSource,
            new Vector2(left + tabSize.x * 1.5f + gap, oldTop - tabSize.y * 0.5f));

        ballTabButton.onClick.AddListener(ShowBallTab);
        trailTabButton.onClick.AddListener(ShowTrailTab);
        UpdateTabVisuals();
    }

    private Button CreateTabButton(string name, string label, RectTransform listRT, Image styleSource, Vector2 anchoredPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = listRT.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(listRT.parent, false);
        rt.SetSiblingIndex(listRT.GetSiblingIndex() + 1);
        rt.anchorMin = listRT.anchorMin;
        rt.anchorMax = listRT.anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = tabSize;
        rt.anchoredPosition = anchoredPos;

        var img = go.GetComponent<Image>();
        if (styleSource != null && styleSource.sprite != null)
        {
            img.sprite = styleSource.sprite;
            img.type = styleSource.type;
            img.pixelsPerUnitMultiplier = styleSource.pixelsPerUnitMultiplier;
        }

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        var textGO = new GameObject("Text", typeof(RectTransform));
        textGO.layer = go.layer;
        var trt = (RectTransform)textGO.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        var tmp = textGO.AddComponent<TextMeshProUGUI>();
        if (uiFont != null) tmp.font = uiFont;
        tmp.text = label;
        tmp.fontSize = 36;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private void UpdateTabVisuals()
    {
        StyleTab(ballTabButton, currentTab == Tab.Ball);
        StyleTab(trailTabButton, currentTab == Tab.Trail);
    }

    private static void StyleTab(Button btn, bool active)
    {
        if (btn == null) return;
        btn.image.color = active ? Color.white : new Color(1f, 1f, 1f, 0.22f);
        var tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.color = active ? new Color(0.2f, 0.2f, 0.2f, 1f) : new Color(1f, 1f, 1f, 0.85f);
    }

    // ───────────────────────────── 목록 ─────────────────────────────

    /// <summary>현재 탭 내용으로 슬롯 목록을 다시 만듭니다.</summary>
    public void BuildList()
    {
        if (slotContainer == null || slotTemplate == null) return;

        // 이전에 복제한 슬롯 정리 (템플릿 제외). 먼저 비활성화해서 레이아웃에서 즉시 빠지게 함
        for (int i = slotContainer.childCount - 1; i >= 0; i--)
        {
            var child = slotContainer.GetChild(i);
            if (child.gameObject != slotTemplate.gameObject)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
        slots.Clear();

        if (currentTab == Tab.Trail) BuildTrailList();
        else BuildSkinList();

        UpdateTabVisuals();
        RefreshSelection();
    }

    private void BuildSkinList()
    {
        var mgr = PlayerSkinManager.Instance;
        if (mgr == null || mgr.database == null) return;
        var db = mgr.database;

        // 첫 칸: 기본 공 (템플릿 자신)
        slotTemplate.gameObject.SetActive(true);
        slotTemplate.Setup(PlayerSkinDatabase.DefaultSkinId, db.defaultSprite, OnSkinSlotClicked);
        slots.Add(slotTemplate);

        // 나머지: 커스터마이즈 스킨
        foreach (var entry in db.skins)
        {
            if (entry == null || entry.sprite == null || string.IsNullOrEmpty(entry.id)) continue;
            var slot = Instantiate(slotTemplate, slotContainer);
            slot.gameObject.SetActive(true);
            slot.Setup(entry.id, entry.sprite, OnSkinSlotClicked);
            slots.Add(slot);
        }
    }

    private void BuildTrailList()
    {
        var styles = TrailStyles.All;
        for (int i = 0; i < styles.Length; i++)
        {
            PlayerSkinSlot slot;
            if (i == 0)
            {
                slot = slotTemplate;
            }
            else
            {
                slot = Instantiate(slotTemplate, slotContainer);
            }
            slot.gameObject.SetActive(true);
            slot.Setup(styles[i].id, TrailAssets.GetPreview(styles[i].id), OnTrailSlotClicked);
            slots.Add(slot);
        }
    }

    private TMP_FontAsset FindUIFont()
    {
        TMP_Text src = null;
        if (closeButton != null) src = closeButton.GetComponentInChildren<TMP_Text>(true);
        if (src == null && customizePanel != null) src = customizePanel.GetComponentInChildren<TMP_Text>(true);
        return src != null ? src.font : null;
    }

    private void OnSkinSlotClicked(string id)
    {
        if (PlayerSkinManager.Instance != null) PlayerSkinManager.Instance.SelectSkin(id);
    }

    private void OnTrailSlotClicked(string id)
    {
        TrailStyleManager.Select(id);
    }

    private void HandleSkinChanged(string id) => RefreshSelection();
    private void HandleTrailChanged(string id) => RefreshSelection();

    private void RefreshSelection()
    {
        var mgr = PlayerSkinManager.Instance;

        foreach (var slot in slots)
        {
            if (slot == null) continue;
            bool selected = currentTab == Tab.Trail
                ? TrailStyleManager.IsSelected(slot.SkinId)
                : (mgr != null && mgr.IsSelected(slot.SkinId));
            slot.SetSelected(selected);
        }

        if (previewImage != null)
        {
            if (currentTab == Tab.Trail)
                previewImage.sprite = TrailAssets.GetPreview(TrailStyleManager.CurrentId);
            else if (mgr != null)
                previewImage.sprite = mgr.CurrentSprite;
            previewImage.preserveAspect = true;
        }
    }
}
