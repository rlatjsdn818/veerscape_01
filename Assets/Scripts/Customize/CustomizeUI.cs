using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 인스펙터 바인딩 기반 플레이어 커스터마이즈 창.
/// - 상단 탭: BALL (공 스킨) / TRAIL (트레일 스타일) / OUTLINE (공 테두리 색) / INPUT (누를 때 파티클) / ITEM (소모형 아이템). 탭 버튼은 런타임에 자동 생성됩니다.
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

    [Header("Shop")]
    [Tooltip("가격 데이터 (없으면 전부 무료)")]
    public ShopData shopData;
    [Tooltip("보유 샤드(코인) 표시 텍스트")]
    public TMP_Text coinText;
    [Tooltip("보유 코인 표시 형식 ({0} = 개수)")]
    public string coinFormat = "SHARDS  {0}";
    [Tooltip("구매 확인 문구 ({0} = 가격)")]
    public string confirmFormat = "BUY? {0}";
    [Tooltip("코인 부족 문구")]
    public string notEnoughText = "NOT ENOUGH";
    [Tooltip("아이템 칸 문구 ({0} = 보유 수, {1} = 최대, {2} = 가격)")]
    public string itemFormat = "{0}/{1}  |  {2}";
    [Tooltip("아이템 최대 보유 시 문구 ({0} = 보유 수, {1} = 최대)")]
    public string itemFullFormat = "{0}/{1}  MAX";

    [Header("Tabs (자동 생성)")]
    public string ballTabLabel = "BALL";
    public string trailTabLabel = "TRAIL";
    public string outlineTabLabel = "OUTLINE";
    public string inputTabLabel = "INPUT";
    public string itemTabLabel = "ITEM";
    public Vector2 tabSize = new Vector2(220f, 70f);

    private enum Tab { Ball, Trail, Outline, Input, Item }
    private const string ShieldItemId = "shield";
    private Tab currentTab = Tab.Ball;

    private readonly List<PlayerSkinSlot> slots = new List<PlayerSkinSlot>();
    private PlayerSkinManager subscribed;

    private Button ballTabButton, trailTabButton, outlineTabButton, inputTabButton, itemTabButton;

    // 구매 확인 대기 중인 항목 / 코인 부족 표시 중인 항목
    private string pendingBuyId;
    private string notEnoughId;
    private ScrollRect listScroll;
    private TMP_FontAsset uiFont;

    void Start()
    {
        if (openButton != null) openButton.onClick.AddListener(Open);
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        subscribed = PlayerSkinManager.Instance;
        if (subscribed != null) subscribed.OnSkinChanged += HandleSkinChanged;
        TrailStyleManager.OnStyleChanged += HandleTrailChanged;
        PlayerOutlineManager.OnOutlineChanged += HandleOutlineChanged;
        ClickEffectManager.OnChanged += HandleInputChanged;
        Wallet.OnChanged += HandleWalletChanged;
        Shop.OnOwnershipChanged += HandleOwnershipChanged;
        ShieldInventory.OnChanged += HandleShieldChanged;

        // 보유하지 않은 항목을 장착 중이면 기본(첫 번째)으로 되돌림
        EnsureEquippedOwned();

        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart += Close;

        if (slotContainer != null) listScroll = slotContainer.GetComponentInParent<ScrollRect>(true);
        uiFont = FindUIFont();
        CreateTabs();
        if (coinText == null) coinText = CreateCoinText();

        BuildList();

        if (customizePanel != null) customizePanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (subscribed != null) subscribed.OnSkinChanged -= HandleSkinChanged;
        TrailStyleManager.OnStyleChanged -= HandleTrailChanged;
        PlayerOutlineManager.OnOutlineChanged -= HandleOutlineChanged;
        ClickEffectManager.OnChanged -= HandleInputChanged;
        Wallet.OnChanged -= HandleWalletChanged;
        Shop.OnOwnershipChanged -= HandleOwnershipChanged;
        ShieldInventory.OnChanged -= HandleShieldChanged;
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart -= Close;
    }

    public void Open()
    {
        if (customizePanel == null) return;
        // 타이틀 등 다른 패널은 숨기고 커스터마이즈 창만 표시
        if (UIManager.Instance != null) UIManager.Instance.ShowOverlay(customizePanel);
        else customizePanel.SetActive(true);
        pendingBuyId = notEnoughId = null;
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
    public void ShowOutlineTab() => SwitchTab(Tab.Outline);
    public void ShowInputTab() => SwitchTab(Tab.Input);
    public void ShowItemTab() => SwitchTab(Tab.Item);

    private void SwitchTab(Tab tab)
    {
        if (currentTab == tab) return;
        currentTab = tab;
        pendingBuyId = notEnoughId = null;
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

        // 탭 5개가 목록 폭 안에 들어가도록 폭 조절
        const int tabCount = 5;
        float tabW = Mathf.Min(tabSize.x, (listRT.rect.width - gap * (tabCount - 1)) / tabCount);
        Vector2 ts = new Vector2(tabW, tabSize.y);
        float y = oldTop - tabSize.y * 0.5f;

        ballTabButton = CreateTabButton("BallTab", ballTabLabel, listRT, styleSource, ts,
            new Vector2(left + tabW * 0.5f, y));
        trailTabButton = CreateTabButton("TrailTab", trailTabLabel, listRT, styleSource, ts,
            new Vector2(left + tabW * 1.5f + gap, y));
        outlineTabButton = CreateTabButton("OutlineTab", outlineTabLabel, listRT, styleSource, ts,
            new Vector2(left + tabW * 2.5f + gap * 2f, y));
        inputTabButton = CreateTabButton("InputTab", inputTabLabel, listRT, styleSource, ts,
            new Vector2(left + tabW * 3.5f + gap * 3f, y));
        itemTabButton = CreateTabButton("ItemTab", itemTabLabel, listRT, styleSource, ts,
            new Vector2(left + tabW * 4.5f + gap * 4f, y));

        ballTabButton.onClick.AddListener(ShowBallTab);
        trailTabButton.onClick.AddListener(ShowTrailTab);
        outlineTabButton.onClick.AddListener(ShowOutlineTab);
        inputTabButton.onClick.AddListener(ShowInputTab);
        itemTabButton.onClick.AddListener(ShowItemTab);
        UpdateTabVisuals();
    }

    private Button CreateTabButton(string name, string label, RectTransform listRT, Image styleSource, Vector2 size, Vector2 anchoredPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = listRT.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(listRT.parent, false);
        rt.SetSiblingIndex(listRT.GetSiblingIndex() + 1);
        rt.anchorMin = listRT.anchorMin;
        rt.anchorMax = listRT.anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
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
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 18;
        tmp.fontSizeMax = 36;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private void UpdateTabVisuals()
    {
        StyleTab(ballTabButton, currentTab == Tab.Ball);
        StyleTab(trailTabButton, currentTab == Tab.Trail);
        StyleTab(outlineTabButton, currentTab == Tab.Outline);
        StyleTab(inputTabButton, currentTab == Tab.Input);
        StyleTab(itemTabButton, currentTab == Tab.Item);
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
        else if (currentTab == Tab.Outline) BuildOutlineList();
        else if (currentTab == Tab.Input) BuildInputList();
        else if (currentTab == Tab.Item) BuildItemList();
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

    private void BuildOutlineList()
    {
        var list = PlayerOutlines.All;
        for (int i = 0; i < list.Length; i++)
        {
            var slot = i == 0 ? slotTemplate : Instantiate(slotTemplate, slotContainer);
            slot.gameObject.SetActive(true);
            slot.Setup(list[i].id, PlayerOutlines.GetPreview(list[i].id), OnOutlineSlotClicked);
            slots.Add(slot);
        }
    }

    private void BuildInputList()
    {
        var list = ClickEffects.All;
        for (int i = 0; i < list.Length; i++)
        {
            var slot = i == 0 ? slotTemplate : Instantiate(slotTemplate, slotContainer);
            slot.gameObject.SetActive(true);
            slot.Setup(list[i], ClickEffects.GetPreview(list[i]), OnInputSlotClicked);
            slots.Add(slot);
        }
    }

    private void BuildItemList()
    {
        // 지금은 쉴드 하나뿐 (템플릿 자신을 사용)
        slotTemplate.gameObject.SetActive(true);
        slotTemplate.Setup(ShieldItemId, ShieldVisual.IconSprite, OnItemSlotClicked);
        slots.Add(slotTemplate);
    }

    /// <summary>
    /// 소모형 아이템: 첫 클릭 = 구매 확인, 같은 칸 두 번째 클릭 = 구매 (최대 개수까지 반복 구매 가능)
    /// </summary>
    private void OnItemSlotClicked(string id)
    {
        if (id != ShieldItemId) return;
        if (ShieldInventory.IsFull)
        {
            pendingBuyId = notEnoughId = null;
            RefreshSelection();
            return;
        }

        if (pendingBuyId != id)
        {
            pendingBuyId = id;
            notEnoughId = null;
            RefreshSelection();
            return;
        }

        pendingBuyId = null;
        int price = shopData != null ? shopData.shieldPrice : 0;
        if (ShieldInventory.TryBuy(price))
        {
            notEnoughId = null;
            if (SFXManager.Instance != null) SFXManager.Instance.PlayPurchase();
        }
        else
        {
            notEnoughId = id;
        }
        RefreshSelection();
    }

    private void HandleShieldChanged(int count) => RefreshSelection();

    /// <summary>보유 코인 텍스트가 연결되어 있지 않으면 창 오른쪽 위에 자동 생성</summary>
    private TMP_Text CreateCoinText()
    {
        if (customizePanel == null) return null;
        var go = new GameObject("CoinText", typeof(RectTransform));
        go.layer = customizePanel.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(customizePanel.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(600f, 80f);
        rt.anchoredPosition = new Vector2(-80f, -70f);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (uiFont != null) tmp.font = uiFont;
        tmp.fontSize = 48;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Right;
        tmp.color = new Color(1f, 0.85f, 0.25f, 1f); // 샤드 노란색
        tmp.raycastTarget = false;
        return tmp;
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
        if (!HandlePurchase(ShopData.Category.Ball, id)) return;
        if (PlayerSkinManager.Instance != null) PlayerSkinManager.Instance.SelectSkin(id);
    }

    private void OnTrailSlotClicked(string id)
    {
        if (!HandlePurchase(ShopData.Category.Trail, id)) return;
        TrailStyleManager.Select(id);
    }

    private void OnOutlineSlotClicked(string id)
    {
        if (!HandlePurchase(ShopData.Category.Outline, id)) return;
        PlayerOutlineManager.Select(id);
    }

    private void OnInputSlotClicked(string id)
    {
        if (!HandlePurchase(ShopData.Category.Input, id)) return;
        ClickEffectManager.Select(id);
    }

    /// <summary>
    /// 보유 중이면 true. 미보유면 첫 클릭 = 구매 확인, 같은 칸 두 번째 클릭 = 구매.
    /// 구매에 성공하면 true (바로 장착).
    /// </summary>
    private bool HandlePurchase(ShopData.Category category, string id)
    {
        if (Shop.IsOwned(shopData, category, id))
        {
            pendingBuyId = notEnoughId = null;
            return true;
        }

        if (pendingBuyId != id)
        {
            pendingBuyId = id;
            notEnoughId = null;
            RefreshSelection();
            return false;
        }

        pendingBuyId = null;
        if (Shop.TryBuy(shopData, category, id))
        {
            notEnoughId = null;
            if (SFXManager.Instance != null) SFXManager.Instance.PlayPurchase();
            return true;
        }

        notEnoughId = id;
        RefreshSelection();
        return false;
    }

    private void EnsureEquippedOwned()
    {
        var mgr = PlayerSkinManager.Instance;
        if (mgr != null && !Shop.IsOwned(shopData, ShopData.Category.Ball, mgr.CurrentSkinId))
            mgr.SelectSkin(PlayerSkinDatabase.DefaultSkinId);
        if (!Shop.IsOwned(shopData, ShopData.Category.Trail, TrailStyleManager.CurrentId))
            TrailStyleManager.Select(TrailStyles.Default);
        if (!Shop.IsOwned(shopData, ShopData.Category.Outline, PlayerOutlineManager.CurrentId))
            PlayerOutlineManager.Select(PlayerOutlines.Default);
        if (!Shop.IsOwned(shopData, ShopData.Category.Input, ClickEffectManager.CurrentId))
            ClickEffectManager.Select(ClickEffects.Default);
    }

    private void HandleWalletChanged(int balance) => RefreshSelection();

    private void HandleOwnershipChanged()
    {
        EnsureEquippedOwned();   // 보유 초기화 시 장착도 기본으로
        RefreshSelection();
    }

    private void HandleSkinChanged(string id) => RefreshSelection();
    private void HandleTrailChanged(string id) => RefreshSelection();
    private void HandleOutlineChanged(string id) => RefreshSelection();
    private void HandleInputChanged(string id) => RefreshSelection();

    private void RefreshSelection()
    {
        var mgr = PlayerSkinManager.Instance;

        if (currentTab == Tab.Item)
        {
            RefreshItemSlots();
        }
        else foreach (var slot in slots)
        {
            if (slot == null) continue;
            bool selected;
            ShopData.Category category;
            if (currentTab == Tab.Trail)
            {
                selected = TrailStyleManager.IsSelected(slot.SkinId);
                category = ShopData.Category.Trail;
            }
            else if (currentTab == Tab.Outline)
            {
                selected = PlayerOutlineManager.IsSelected(slot.SkinId);
                category = ShopData.Category.Outline;
            }
            else if (currentTab == Tab.Input)
            {
                selected = ClickEffectManager.IsSelected(slot.SkinId);
                category = ShopData.Category.Input;
            }
            else
            {
                selected = mgr != null && mgr.IsSelected(slot.SkinId);
                category = ShopData.Category.Ball;
            }
            slot.SetSelected(selected);

            bool owned = Shop.IsOwned(shopData, category, slot.SkinId);
            int price = shopData != null ? shopData.GetPrice(category, slot.SkinId) : 0;
            string message = null;
            if (!owned && slot.SkinId == notEnoughId) message = notEnoughText;
            else if (!owned && slot.SkinId == pendingBuyId) message = string.Format(confirmFormat, price);
            slot.SetShopState(!owned, price, message);
        }

        if (coinText != null) coinText.text = string.Format(coinFormat, Wallet.Balance);

        if (previewImage != null)
        {
            if (currentTab == Tab.Item)
                previewImage.sprite = ShieldVisual.IconSprite;
            else if (currentTab == Tab.Trail)
                previewImage.sprite = TrailAssets.GetPreview(TrailStyleManager.CurrentId);
            else if (currentTab == Tab.Outline)
                previewImage.sprite = PlayerOutlines.GetPreview(PlayerOutlineManager.CurrentId);
            else if (currentTab == Tab.Input)
                previewImage.sprite = ClickEffects.GetPreview(ClickEffectManager.CurrentId);
            else if (mgr != null)
                previewImage.sprite = mgr.CurrentSprite;
            previewImage.preserveAspect = true;
        }
    }

    private void RefreshItemSlots()
    {
        int count = ShieldInventory.Count;
        int price = shopData != null ? shopData.shieldPrice : 0;
        foreach (var slot in slots)
        {
            if (slot == null) continue;
            slot.SetSelected(false);
            string text;
            if (slot.SkinId == notEnoughId) text = notEnoughText;
            else if (slot.SkinId == pendingBuyId) text = string.Format(confirmFormat, price);
            else if (count >= ShieldInventory.Max) text = string.Format(itemFullFormat, count, ShieldInventory.Max);
            else text = string.Format(itemFormat, count, ShieldInventory.Max, price);
            slot.SetItemState(count == 0, text);
        }
    }
}
