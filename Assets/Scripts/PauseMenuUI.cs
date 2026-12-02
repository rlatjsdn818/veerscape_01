using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 일시정지 창 (인스펙터 바인딩 기반).
/// - 게임 시작 후(Playing) Esc 로 일시정지 / 재개 토글
/// - BGM / SFX 볼륨 슬라이더 (옵션 창과 같은 PlayerPrefs 값 공유)
/// - 메인화면으로 나가기 버튼
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("일시정지 창 패널")]
    public GameObject pausePanel;

    [Header("Volume")]
    [Tooltip("음악(BGM) 볼륨 슬라이더")]
    public Slider bgmSlider;
    [Tooltip("사운드(SFX) 볼륨 슬라이더")]
    public Slider sfxSlider;

    [Header("Buttons")]
    [Tooltip("메인화면으로 나가기 버튼")]
    public Button mainMenuButton;

    private GameManager gm;

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnPauseChanged += HandlePauseChanged;
            gm.OnGameOver += HandleGameOver;
        }

        if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(OnBGMChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSFXChanged);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);

        if (pausePanel != null) pausePanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnPauseChanged -= HandlePauseChanged;
            gm.OnGameOver -= HandleGameOver;
        }
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing) return;
        if (EscapePressed()) gm.SetPaused(!gm.IsPaused);
    }

    private static bool EscapePressed()
    {
        bool pressed = Input.GetKeyDown(KeyCode.Escape);
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) pressed = true;
#endif
        return pressed;
    }

    private void HandlePauseChanged(bool paused)
    {
        if (pausePanel == null) return;
        pausePanel.SetActive(paused);
        if (paused) SyncSliders();
    }

    private void HandleGameOver()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    /// <summary>옵션 창에서 바꾼 값과 맞추기 위해 저장값으로 슬라이더 갱신</summary>
    private void SyncSliders()
    {
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("BGMVolume", 1f));
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("SFXVolume", 1f));
    }

    private void OnBGMChanged(float value)
    {
        if (BGMManager.Instance != null) BGMManager.Instance.SetVolume(value);
    }

    private void OnSFXChanged(float value)
    {
        if (SFXManager.Instance != null) SFXManager.Instance.SetVolume(value);
    }

    private void OnMainMenuClicked()
    {
        if (gm != null) gm.SetPaused(false);
        if (UIManager.Instance != null) UIManager.Instance.OnToMenuClicked();
    }
}
