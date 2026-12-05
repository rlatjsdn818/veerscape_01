using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// 인스펙터 바인딩 기반 UI 매니저 (TextMeshPro 지원)
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Panels")]
    public GameObject titlePanel;
    public GameObject hudPanel;
    public GameObject gameOverPanel;
    public GameObject optionsPanel;

    [Header("HUD Elements")]
    public TMP_Text distanceText;
    public TMP_Text zoneChangeText;
    public TMP_Text shardCountText;
    [Tooltip("이번 판 샤드 표시 형식 ({0} = 개수)")]
    public string shardCountFormat = "SHARDS  {0}";

    [Header("Title Elements")]
    public TMP_Text bestDistanceText;
    [Tooltip("총 보유 샤드 표시 텍스트 (메인 화면)")]
    public TMP_Text totalShardText;
    [Tooltip("총 보유 샤드 표시 형식 ({0} = 개수)")]
    public string totalShardFormat = "SHARDS  {0}";
    public Button startButton;
    public Button optionsButton; // 옵션 창 열기 버튼
    public Button exitButton;    // 게임 종료 버튼

    [Header("Options Elements")]
    public Slider bgmSlider; // BGM 볼륨 조절 슬라이더
    public Slider sfxSlider; // SFX 볼륨 조절 슬라이더
    public Button optionsCloseButton; // 옵션 창 닫기 버튼
    public Button resetScoreButton; // 최고 기록 및 리더보드 초기화 버튼

    [Header("Keybind Elements (Dynamic List / No Prefab Asset Required)")]
    public Transform keyContainer;        // 키 아이템들이 나열될 부모 (Layout Group 등)
    public GameObject keyItemTemplate;    // 씬 내 템플릿 오브젝트 (텍스트 + 삭제버튼 포함, 기본 비활성화)
    public Button addKeyButton;           // + 새 키 추가 버튼
    public Button resetKeybindsButton;    // 기본값 초기화 버튼
    public TMP_Text keybindStatusText;    // 상태 안내 문구 ("Press any key...")

    [Header("Keybind List Layout")]
    [Tooltip("스크롤 없이 한 번에 보여줄 키 개수. 이보다 많으면 목록이 스크롤됩니다.")]
    [Min(1)] public int maxVisibleKeys = 4;
    [Tooltip("등록 가능한 최대 키 개수 (0 = 무제한)")]
    [Min(0)] public int maxKeybinds = 8;
    [Tooltip("스크롤바 두께(px)")]
    public float keyScrollbarWidth = 6f;

    [Header("Game Over Elements")]
    public TMP_Text finalDistanceText;
    public TMP_Text finalBestText;
    public TMP_Text finalShardText;
    public Button restartButton;   // 바로 재시작 버튼
    public Button toMenuButton;    // 타이틀 메뉴 복귀 버튼
    [Tooltip("기존 인스펙터 호환용 (toMenuButton 미할당 시 대신 사용)")]
    public Button retryButton;

    private GameManager gm;
    private float zoneChangeTimer;
    private float titleShowTime;
    private float gameOverTime;
    private bool isListeningForKey = false;
    private ScrollRect keyScrollRect;

    // 씬 재로드 후 곧바로 게임을 시작할지 여부
    private static bool autoStartNextRun = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    System.Collections.IEnumerator Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart += ShowHUD;
            gm.OnGameOver += ShowGameOver;
            gm.OnZoneChanged += ShowZoneChange;
            gm.OnShardCollected += UpdateShardUI;
            Wallet.OnChanged += UpdateTotalShardUI;
        }

        // 바로 재시작 버튼 연결
        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }

        // 메뉴 복귀 버튼 연결
        if (toMenuButton != null)
        {
            toMenuButton.onClick.AddListener(OnToMenuClicked);
        }
        else if (retryButton != null)
        {
            retryButton.onClick.AddListener(OnToMenuClicked);
        }

        // 시작 버튼 연결 (타이틀 화면에서만 활성)
        if (startButton != null)
        {
            startButton.onClick.AddListener(OnStartClicked);
        }

        // 옵션 버튼 연결
        if (optionsButton != null)
        {
            optionsButton.onClick.AddListener(OpenOptions);
        }

        if (optionsCloseButton != null)
        {
            optionsCloseButton.onClick.AddListener(CloseOptions);
        }

        // 게임 종료 버튼 연결
        if (exitButton != null)
        {
            exitButton.onClick.AddListener(QuitGame);
        }

        // 슬라이더 초기값 및 리스너 등록
        InitOptionsSliders();

        // 키바인딩 UI 초기화 및 이벤트 연결
        InitKeybindUI();

        if (autoStartNextRun)
        {
            // 재시작 시 타이틀 패널 깜빡임 방지 및 HUD 선표시
            ClearOverlayMemory();
            if (titlePanel != null) titlePanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (optionsPanel != null) optionsPanel.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(true);

            // 다른 모든 스크립트(PlayerController, CameraController 등)의 Start()가 완료되도록 1프레임 대기
            yield return null;

            autoStartNextRun = false;
            if (gm != null)
            {
                gm.StartGame();
            }
        }
        else
        {
            ShowTitle();
        }
    }

    private void InitOptionsSliders()
    {
        if (bgmSlider != null)
        {
            float bgmVol = PlayerPrefs.GetFloat("BGMVolume", 1f);
            bgmSlider.value = bgmVol;
            bgmSlider.onValueChanged.AddListener(OnBGMVolumeChanged);
        }

        if (sfxSlider != null)
        {
            float sfxVol = PlayerPrefs.GetFloat("SFXVolume", 1f);
            sfxSlider.value = sfxVol;
            sfxSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        }

        if (resetScoreButton != null)
        {
            resetScoreButton.onClick.AddListener(OnResetScoreClicked);
        }
    }

    private void OnBGMVolumeChanged(float value)
    {
        if (BGMManager.Instance != null)
        {
            BGMManager.Instance.SetVolume(value);
        }
    }

    private void OnSFXVolumeChanged(float value)
    {
        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.SetVolume(value);
        }
    }

    public void OnResetScoreClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetBestDistance();
        }
        if (LeaderboardManager.Instance != null)
        {
            LeaderboardManager.Instance.ClearLeaderboard();
        }
        if (bestDistanceText != null)
        {
            bestDistanceText.text = "";
        }
    }

    /// <summary>옵션 창이 열려 있는지 (메인화면 / 일시정지 공용)</summary>
    public bool IsOptionsOpen => optionsPanel != null && optionsPanel.activeSelf;

    /// <summary>옵션 창이 닫혔을 때 (일시정지 창 복귀용)</summary>
    public event System.Action OnOptionsClosed;

    /// <summary>이번 프레임의 Esc 를 옵션 창(닫기 / 키 입력 취소)이 이미 사용했는지</summary>
    public bool EscapeConsumedThisFrame => escapeConsumedFrame == Time.frameCount;
    private int escapeConsumedFrame = -1;

    #region Overlay Panels (겹침 방지)
    // 오버레이 패널(옵션 / 커스터마이즈 / 일시정지)을 열 때 같은 캔버스의 다른 패널을 잠시 숨기고,
    // 닫을 때 숨겼던 패널만 그대로 되돌립니다. 패널 위에 패널이 겹쳐 보이지 않도록 하기 위함.
    private readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.List<GameObject>> overlayHidden
        = new System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.List<GameObject>>();

    /// <summary>overlay 패널만 보이도록 형제 패널들을 숨기고 overlay 를 엽니다. (검정 페이드 전환)</summary>
    public void ShowOverlay(GameObject overlay)
    {
        if (overlay == null) return;
        ScreenFader.Transition(() => ShowOverlayImmediate(overlay));
    }

    /// <summary>overlay 패널을 닫고, 열 때 숨겼던 패널들을 다시 보이게 합니다. (검정 페이드 전환)</summary>
    public void HideOverlay(GameObject overlay)
    {
        if (overlay == null) return;
        ScreenFader.Transition(() => HideOverlayImmediate(overlay));
    }

    /// <summary>페이드 없이 바로 overlay 를 엽니다.</summary>
    public void ShowOverlayImmediate(GameObject overlay)
    {
        if (overlay == null) return;
        Transform parent = overlay.transform.parent;

        if (!overlayHidden.TryGetValue(overlay, out var hidden))
        {
            hidden = new System.Collections.Generic.List<GameObject>();
            overlayHidden[overlay] = hidden;
        }

        if (parent != null)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                GameObject other = parent.GetChild(i).gameObject;
                if (other == overlay || !other.activeSelf) continue;
                other.SetActive(false);
                if (!hidden.Contains(other)) hidden.Add(other);
            }
        }

        overlay.transform.SetAsLastSibling();
        overlay.SetActive(true);
    }

    /// <summary>페이드 없이 바로 overlay 를 닫습니다.</summary>
    public void HideOverlayImmediate(GameObject overlay)
    {
        if (overlay == null) return;
        overlay.SetActive(false);

        if (overlayHidden.TryGetValue(overlay, out var hidden))
        {
            foreach (var go in hidden)
            {
                if (go != null) go.SetActive(true);
            }
            hidden.Clear();
        }
    }

    /// <summary>기본 화면(타이틀 / HUD / 게임오버)이 바뀌면 이전 복원 기록은 버립니다.</summary>
    private void ClearOverlayMemory()
    {
        foreach (var kv in overlayHidden) kv.Value.Clear();
    }
    #endregion

    public void OpenOptions()
    {
        if (optionsPanel != null)
        {
            // 다른 패널(타이틀 / 일시정지 등)은 숨기고 옵션 창만 표시
            ShowOverlay(optionsPanel);
            SyncVolumeSliders();
            RefreshKeybindList();
            UpdateKeybindStatus("");
            if (keyScrollRect != null) keyScrollRect.verticalNormalizedPosition = 1f; // 맨 위부터 표시
        }
    }

    public void CloseOptions()
    {
        if (optionsPanel != null && optionsPanel.activeSelf)
        {
            isListeningForKey = false;
            HideOverlay(optionsPanel); // 열기 전에 보이던 패널 복원
            OnOptionsClosed?.Invoke();
        }
    }

    /// <summary>저장된 볼륨 값으로 슬라이더 표시만 갱신 (이벤트 발생 없음)</summary>
    private void SyncVolumeSliders()
    {
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("BGMVolume", 1f));
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("SFXVolume", 1f));
    }

    /// <summary>Esc 가 이번 프레임에 눌렸는지 (레거시 Input + New Input System)</summary>
    public static bool EscapePressedThisFrame()
    {
        bool pressed = Input.GetKeyDown(KeyCode.Escape);
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) pressed = true;
#endif
        return pressed;
    }

    /// <summary>게임 종료 (에디터에서는 플레이 모드 중지)</summary>
    public void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 시작 버튼 클릭 시 게임 시작
    private void OnStartClicked()
    {
        if (gm == null || ScreenFader.IsBusy) return;
        // 타이틀 → 게임 화면: 검정 페이드 전환
        ScreenFader.Transition(() =>
        {
            if (gm != null && gm.CurrentState == GameManager.GameState.Title) gm.StartGame();
        });
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= ShowHUD;
            gm.OnGameOver -= ShowGameOver;
            gm.OnZoneChanged -= ShowZoneChange;
            gm.OnShardCollected -= UpdateShardUI;
            Wallet.OnChanged -= UpdateTotalShardUI;
        }

        if (KeybindManager.HasInstance)
        {
            KeybindManager.Instance.OnKeybindsChanged -= RefreshKeybindList;
        }
    }

    void Update()
    {
        if (isListeningForKey)
        {
            // 키 입력 대기 중의 Esc 는 "바인딩 취소" 로만 사용
            if (EscapePressedThisFrame()) escapeConsumedFrame = Time.frameCount;
            CheckKeyInputForBinding();
        }
        else if (IsOptionsOpen && EscapePressedThisFrame())
        {
            // 옵션 창이 열려 있으면 Esc 로 닫기 (메인화면 / 일시정지 공용)
            escapeConsumedFrame = Time.frameCount;
            CloseOptions();
        }

        if (gm == null) return;

        // 게임오버 화면에서 바로 재시작 단축키 (0.25초 쿨다운 후 스페이스/R/엔터 또는 등록된 점프 키 입력 시 즉시 재시작)
        if (gm.CurrentState == GameManager.GameState.GameOver && gameOverPanel != null && gameOverPanel.activeInHierarchy)
        {
            if (Time.unscaledTime - gameOverTime >= 0.25f)
            {
                // 이름 입력칸에 타이핑 중이면 단축키 무시 (스페이스/R/엔터가 글자 입력이므로)
                if (IsTypingInInputField()) lastTypingTime = Time.unscaledTime;
                // 타이핑 중이거나 방금 입력을 끝낸 직후(엔터로 등록한 순간 포함)에는 무시
                bool typing = Time.unscaledTime - lastTypingTime < 0.3f;
                // 마우스로 UI(입력칸 / 버튼 등)를 누른 클릭은 재시작으로 치지 않음
                bool mouseOnUI = (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
                                 && UnityEngine.EventSystems.EventSystem.current != null
                                 && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

                bool quickRestart = !typing && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.R));
                if (!quickRestart && !typing && !mouseOnUI && KeybindManager.Instance != null && KeybindManager.Instance.IsActionTriggered())
                {
                    quickRestart = true;
                }

                if (quickRestart)
                {
                    OnRestartClicked();
                }
            }
        }

        // HUD: 거리 실시간 표시
        if (gm.CurrentState == GameManager.GameState.Playing)
        {
            if (distanceText != null)
                distanceText.text = Mathf.FloorToInt(gm.Distance) + "m";
        }

        // 구간 전환 표시 페이드
        if (zoneChangeTimer > 0f)
        {
            zoneChangeTimer -= Time.deltaTime;
            if (zoneChangeText != null)
            {
                float alpha = Mathf.Clamp01(zoneChangeTimer / 0.5f);
                zoneChangeText.color = new Color(zoneChangeText.color.r, zoneChangeText.color.g, zoneChangeText.color.b, alpha);
            }
            if (zoneChangeTimer <= 0f && zoneChangeText != null)
                zoneChangeText.gameObject.SetActive(false);
        }
    }

    #region Keybind UI Logic
    private void InitKeybindUI()
    {
        // 키 목록을 고정 높이 스크롤 영역으로 감싸서 화면 밖으로 넘치지 않게 함
        SetupKeyScrollView();

        // 씬 오브젝트를 강제로 비활성화하거나 파괴하지 않음
        if (keyItemTemplate != null)
        {
            keyItemTemplate.SetActive(true);
        }

        if (addKeyButton != null)
        {
            addKeyButton.onClick.AddListener(OnAddKeyClicked);
        }

        if (resetKeybindsButton != null)
        {
            resetKeybindsButton.onClick.AddListener(OnResetKeybindsClicked);
        }

        if (KeybindManager.Instance != null)
        {
            KeybindManager.Instance.OnKeybindsChanged += RefreshKeybindList;
        }

        RefreshKeybindList();
        UpdateKeybindStatus("");
    }

    private void RefreshKeybindList()
    {
        if (keyContainer == null || keyItemTemplate == null) return;
        if (KeybindManager.Instance == null) return;

        var keys = KeybindManager.Instance.BoundKeys;

        // 기존 자식 중 복제된 것들 정리
        for (int i = keyContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = keyContainer.GetChild(i);
            if (child.gameObject != keyItemTemplate)
            {
                // Destroy는 프레임 끝에 처리되므로 먼저 비활성화해서 레이아웃에서 즉시 빠지게 함
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        // 템플릿 원본 자체는 항상 화면에 보이도록 유지 (첫 번째 키 표시)
        keyItemTemplate.SetActive(true);

        if (keys.Count > 0)
        {
            SetupKeyButton(keyItemTemplate, keys[0]);
        }

        // 두 번째 키부터 추가로 복제 생성
        for (int i = 1; i < keys.Count; i++)
        {
            KeyCode key = keys[i];
            GameObject itemObj = Instantiate(keyItemTemplate, keyContainer);
            itemObj.SetActive(true);
            SetupKeyButton(itemObj, key);
        }
    }

    private void SetupKeyButton(GameObject itemObj, KeyCode key)
    {
        TMP_Text label = itemObj.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = KeybindManager.GetKeyDisplayName(key);
        }

        Button btn = itemObj.GetComponent<Button>();
        if (btn == null) btn = itemObj.GetComponentInChildren<Button>(true);

        if (btn != null)
        {
            btn.onClick.RemoveAllListeners();
            KeyCode targetKey = key;
            btn.onClick.AddListener(() =>
            {
                if (KeybindManager.Instance != null)
                {
                    if (KeybindManager.Instance.BoundKeys.Count <= 1)
                    {
                        UpdateKeybindStatus("At least one key is required.");
                        return;
                    }

                    string keyName = KeybindManager.GetKeyDisplayName(targetKey);
                    if (KeybindManager.Instance.RemoveKey(targetKey))
                    {
                        UpdateKeybindStatus($"'{keyName}' removed.");
                    }
                }
            });
        }
    }

    /// <summary>
    /// keyContainer를 런타임에 ScrollRect(마스크 + 얇은 스크롤바)로 감쌉니다.
    /// 씬 구조를 직접 수정하지 않아도 되며, 이미 ScrollRect 안에 있으면 그걸 그대로 사용합니다.
    /// </summary>
    private void SetupKeyScrollView()
    {
        if (keyScrollRect != null) return;
        RectTransform content = keyContainer as RectTransform;
        if (content == null || content.parent == null) return;

        // 씬에서 직접 ScrollView를 구성해둔 경우 재사용
        ScrollRect existing = content.parent.GetComponentInParent<ScrollRect>();
        if (existing != null && existing.content == content)
        {
            keyScrollRect = existing;
            return;
        }

        // 표시 영역 크기 계산 (템플릿 크기 + 레이아웃 패딩/간격 기준)
        float itemW = 200f, itemH = 76f;
        if (keyItemTemplate != null && keyItemTemplate.transform is RectTransform trt)
        {
            itemW = trt.rect.width;
            itemH = trt.rect.height;
        }
        float spacing = 0f;
        RectOffset pad = new RectOffset();
        var vlg = content.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            spacing = vlg.spacing;
            pad = vlg.padding;
        }
        int rows = Mathf.Max(1, maxVisibleKeys);
        float viewH = pad.top + pad.bottom + rows * itemH + (rows - 1) * spacing;
        float viewW = Mathf.Max(content.rect.width, pad.left + pad.right + itemW) + keyScrollbarWidth + 4f;

        // 1) 뷰포트 (기존 KeyContainer 자리에 그대로 배치)
        var viewGO = new GameObject("KeyScrollView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        viewGO.layer = content.gameObject.layer;
        var viewRT = (RectTransform)viewGO.transform;
        viewRT.SetParent(content.parent, false);
        viewRT.SetSiblingIndex(content.GetSiblingIndex());
        viewRT.anchorMin = content.anchorMin;
        viewRT.anchorMax = content.anchorMax;
        viewRT.pivot = content.pivot;
        viewRT.anchoredPosition = content.anchoredPosition;
        viewRT.sizeDelta = new Vector2(viewW, viewH);

        var viewImg = viewGO.GetComponent<Image>();
        viewImg.color = new Color(0f, 0f, 0f, 0f); // 투명하지만 빈 공간에서도 휠 스크롤 받도록 raycast 유지

        // 2) 기존 KeyContainer를 콘텐츠로 이동 (왼쪽 상단 기준, 스크롤바 공간 확보)
        content.SetParent(viewRT, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;

        // 3) 얇은 세로 스크롤바 (오른쪽 끝)
        var sbGO = new GameObject("KeyScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        sbGO.layer = content.gameObject.layer;
        var sbRT = (RectTransform)sbGO.transform;
        sbRT.SetParent(viewRT, false);
        sbRT.anchorMin = new Vector2(1f, 0f);
        sbRT.anchorMax = new Vector2(1f, 1f);
        sbRT.pivot = new Vector2(1f, 0.5f);
        sbRT.anchoredPosition = Vector2.zero;
        sbRT.sizeDelta = new Vector2(keyScrollbarWidth, -(pad.top + pad.bottom));
        sbGO.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);

        var areaGO = new GameObject("Sliding Area", typeof(RectTransform));
        var areaRT = (RectTransform)areaGO.transform;
        areaRT.SetParent(sbRT, false);
        areaRT.anchorMin = Vector2.zero;
        areaRT.anchorMax = Vector2.one;
        areaRT.offsetMin = Vector2.zero;
        areaRT.offsetMax = Vector2.zero;

        var handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        var handleRT = (RectTransform)handleGO.transform;
        handleRT.SetParent(areaRT, false);
        handleRT.offsetMin = Vector2.zero;
        handleRT.offsetMax = Vector2.zero;
        var handleImg = handleGO.GetComponent<Image>();
        handleImg.color = new Color(1f, 1f, 1f, 0.45f);

        var sb = sbGO.GetComponent<Scrollbar>();
        sb.handleRect = handleRT;
        sb.targetGraphic = handleImg;
        sb.direction = Scrollbar.Direction.BottomToTop;

        // 4) ScrollRect 설정
        keyScrollRect = viewGO.GetComponent<ScrollRect>();
        keyScrollRect.content = content;
        keyScrollRect.viewport = viewRT;
        keyScrollRect.horizontal = false;
        keyScrollRect.vertical = true;
        keyScrollRect.movementType = ScrollRect.MovementType.Clamped;
        keyScrollRect.scrollSensitivity = 30f;
        keyScrollRect.verticalScrollbar = sb;
        keyScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide; // 넘칠 때만 표시
    }

    /// <summary>레이아웃 갱신 후 키 목록을 맨 아래로 스크롤 (새로 추가한 키가 보이도록)</summary>
    private System.Collections.IEnumerator ScrollKeyListToBottom()
    {
        yield return null;
        if (keyScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            keyScrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private bool IsKeybindLimitReached()
    {
        return maxKeybinds > 0 && KeybindManager.Instance != null
            && KeybindManager.Instance.BoundKeys.Count >= maxKeybinds;
    }

    private void OnAddKeyClicked()
    {
        if (isListeningForKey) return;
        if (IsKeybindLimitReached())
        {
            UpdateKeybindStatus($"Up to {maxKeybinds} keys can be bound.");
            return;
        }
        isListeningForKey = true;
        UpdateKeybindStatus("Press a key to bind... (ESC to cancel)");
    }

    private void OnResetKeybindsClicked()
    {
        isListeningForKey = false;
        if (KeybindManager.Instance != null)
        {
            KeybindManager.Instance.ResetToDefaults();
            UpdateKeybindStatus("Reset to default keys.");
            if (keyScrollRect != null) keyScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void UpdateKeybindStatus(string message)
    {
        if (keybindStatusText != null)
        {
            keybindStatusText.text = message;
        }
    }

    private void CheckKeyInputForBinding()
    {
        if (!isListeningForKey) return;

        // 1. 레거시 Input 감지
        foreach (KeyCode k in System.Enum.GetValues(typeof(KeyCode)))
        {
            if (Input.GetKeyDown(k))
            {
                ProcessKeyBinding(k);
                return;
            }
        }

#if ENABLE_INPUT_SYSTEM
        // 2. New Input System 키보드 감지
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                isListeningForKey = false;
                UpdateKeybindStatus("Binding canceled.");
                return;
            }

            if (kb.spaceKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Space); return; }
            if (kb.enterKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Return); return; }
            if (kb.tabKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Tab); return; }
            if (kb.leftShiftKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.LeftShift); return; }
            if (kb.rightShiftKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.RightShift); return; }
            if (kb.leftCtrlKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.LeftControl); return; }
            if (kb.rightCtrlKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.RightControl); return; }
            if (kb.leftAltKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.LeftAlt); return; }
            if (kb.rightAltKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.RightAlt); return; }
            if (kb.upArrowKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.UpArrow); return; }
            if (kb.downArrowKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.DownArrow); return; }
            if (kb.leftArrowKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.LeftArrow); return; }
            if (kb.rightArrowKey.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.RightArrow); return; }

            // A~Z 키
            for (int i = 0; i < 26; i++)
            {
                var key = (UnityEngine.InputSystem.Key)(UnityEngine.InputSystem.Key.A + i);
                if (kb[key].wasPressedThisFrame)
                {
                    ProcessKeyBinding((KeyCode)(KeyCode.A + i));
                    return;
                }
            }

            // 0~9 키
            for (int i = 0; i < 10; i++)
            {
                var key = (UnityEngine.InputSystem.Key)(UnityEngine.InputSystem.Key.Digit0 + i);
                if (kb[key].wasPressedThisFrame)
                {
                    ProcessKeyBinding((KeyCode)(KeyCode.Alpha0 + i));
                    return;
                }
            }

            // F1~F12 키
            for (int i = 0; i < 12; i++)
            {
                var key = (UnityEngine.InputSystem.Key)(UnityEngine.InputSystem.Key.F1 + i);
                if (kb[key].wasPressedThisFrame)
                {
                    ProcessKeyBinding((KeyCode)(KeyCode.F1 + i));
                    return;
                }
            }
        }

        // 3. New Input System 마우스 감지
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Mouse0); return; }
            if (mouse.rightButton.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Mouse1); return; }
            if (mouse.middleButton.wasPressedThisFrame) { ProcessKeyBinding(KeyCode.Mouse2); return; }
        }
#endif
    }

    private void ProcessKeyBinding(KeyCode k)
    {
        if (k == KeyCode.Escape)
        {
            isListeningForKey = false;
            UpdateKeybindStatus("Binding canceled.");
            return;
        }

        if (KeybindManager.Instance != null)
        {
            if (IsKeybindLimitReached())
            {
                isListeningForKey = false;
                UpdateKeybindStatus($"Up to {maxKeybinds} keys can be bound.");
                return;
            }

            bool added = KeybindManager.Instance.AddKey(k);
            if (added)
            {
                UpdateKeybindStatus($"'{KeybindManager.GetKeyDisplayName(k)}' registered.");
                StartCoroutine(ScrollKeyListToBottom());
            }
            else
            {
                UpdateKeybindStatus("Key already registered.");
            }
        }

        isListeningForKey = false;
    }
    #endregion

    private float lastTypingTime = -10f;

    /// <summary>입력칸(TMP_InputField)에 커서가 있어 타이핑 중인지</summary>
    private static bool IsTypingInInputField()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || es.currentSelectedGameObject == null) return false;
        var field = es.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>();
        return field != null && field.isFocused;
    }

    public void ShowTitle()
    {
        ClearOverlayMemory();
        if (titlePanel != null) titlePanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        titleShowTime = Time.time;

        if (bestDistanceText != null && gm != null && gm.BestDistance > 0f)
            bestDistanceText.text = "BEST: " + Mathf.FloorToInt(gm.BestDistance) + "m";
        else if (bestDistanceText != null)
            bestDistanceText.text = "";

        UpdateTotalShardUI(Wallet.Balance);

        // 배경음악 페이드 인 호출
        if (BGMManager.Instance != null)
            BGMManager.Instance.FadeIn();
    }

    void ShowHUD()
    {
        ClearOverlayMemory();
        if (titlePanel != null) titlePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);

        if (distanceText != null) distanceText.text = "0m";
        if (zoneChangeText != null) zoneChangeText.gameObject.SetActive(false);
        UpdateShardUI(0);
    }

    void ShowGameOver()
    {
        gameOverTime = Time.unscaledTime;
        ClearOverlayMemory();
        if (hudPanel != null) hudPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);

        if (finalDistanceText != null)
            finalDistanceText.text = Mathf.FloorToInt(gm.Distance) + "m";
        if (finalBestText != null)
        {
            if (gm != null && gm.IsCheatUsed)
                finalBestText.text = "BEST: " + Mathf.FloorToInt(gm.BestDistance) + "m <color=#FF5555>(CHEAT USED)</color>";
            else
                finalBestText.text = "BEST: " + Mathf.FloorToInt(gm.BestDistance) + "m";
        }
        if (finalShardText != null && gm != null)
            finalShardText.text = "SHARDS: " + gm.ShardsCollected;
    }

    void UpdateShardUI(int count)
    {
        if (shardCountText != null)
            shardCountText.text = string.Format(shardCountFormat, count);
    }

    void UpdateTotalShardUI(int total)
    {
        if (totalShardText != null)
            totalShardText.text = string.Format(totalShardFormat, total);
    }

    void ShowZoneChange(string zoneName)
    {
        if (zoneChangeText != null)
        {
            zoneChangeText.gameObject.SetActive(true);
            zoneChangeText.text = "// " + zoneName;
            zoneChangeText.color = Color.white;
            zoneChangeTimer = 2f;
        }
    }

    /// <summary>
    /// 게임오버 화면에서 바로 재시작: 씬을 완전히 새로고침하여 배경, 구름, 장애물, 카메라 등을 깨끗하게 초기화하고 즉시 게임을 다시 시작합니다.
    /// </summary>
    public void OnRestartClicked()
    {
        if (ScreenFader.IsBusy) return;
        autoStartNextRun = true;
        // 검정으로 페이드 아웃 → 씬 새로고침(바로 게임 시작) → 페이드 인
        ScreenFader.FadeOutAndLoad(SceneManager.GetActiveScene().buildIndex, () => Time.timeScale = 1f);
    }

    /// <summary>
    /// 게임오버 화면에서 타이틀 화면으로 복귀합니다: 씬을 새로고침하여 깨끗한 상태의 타이틀 화면으로 이동합니다.
    /// </summary>
    public void OnToMenuClicked()
    {
        if (ScreenFader.IsBusy) return;
        autoStartNextRun = false;
        // 검정으로 페이드 아웃 → 씬 새로고침(타이틀) → 페이드 인 (일시정지 중이면 멈춘 채로 페이드)
        ScreenFader.FadeOutAndLoad(SceneManager.GetActiveScene().buildIndex, () => Time.timeScale = 1f);
    }

    /// <summary>
    /// 기존 호환용 메서드
    /// </summary>
    public void OnRetryClicked() => OnToMenuClicked();
}
