using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 일시정지 창 (인스펙터 바인딩 기반).
/// - 게임 시작 후(Playing) Esc 로 일시정지 / 재개 토글
/// - 옵션 버튼: 메인화면과 같은 옵션 창(볼륨 / 키바인딩 등)을 그대로 엶
///   옵션 창이 열려 있을 때 Esc 는 옵션 창만 닫고 일시정지 창으로 돌아옴
/// - 메인화면으로 나가기 버튼
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("일시정지 창 패널")]
    public GameObject pausePanel;

    [Header("Buttons")]
    [Tooltip("옵션 창 열기 버튼 (메인화면 옵션과 동일한 창)")]
    public Button optionsButton;
    [Tooltip("메인화면으로 나가기 버튼")]
    public Button mainMenuButton;

    private GameManager gm;
    private UIManager ui;

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnPauseChanged += HandlePauseChanged;
            gm.OnGameOver += HandleGameOver;
        }

        ui = UIManager.Instance;

        if (optionsButton != null) optionsButton.onClick.AddListener(OnOptionsClicked);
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
        if (!UIManager.EscapePressedThisFrame()) return;

        // 옵션 창이 열려 있거나 이번 프레임 Esc 를 옵션 창(키 입력 취소 등)이 이미 썼으면 무시
        if (ui != null && (ui.IsOptionsOpen || ui.EscapeConsumedThisFrame)) return;

        if (ScreenFader.IsBusy) return;
        if (!gm.IsPaused) gm.SetPaused(true); // 일시정지는 즉시 멈추고 창만 페이드로 열림
        else ScreenFader.Transition(() => { if (gm != null) gm.SetPaused(false); }); // 재개는 화면이 검게 가려진 뒤에
    }

    private void HandlePauseChanged(bool paused)
    {
        if (pausePanel == null) return;

        if (paused)
        {
            // HUD 등 다른 패널은 숨기고 일시정지 창만 표시
            if (ui != null) ui.ShowOverlay(pausePanel);
            else pausePanel.SetActive(true);
        }
        else
        {
            if (ui != null && ui.IsOptionsOpen) ui.CloseOptions(); // 재개되면 옵션 창도 닫기
            if (ui != null) ui.HideOverlay(pausePanel);            // 숨겼던 HUD 복원
            else pausePanel.SetActive(false);
        }
    }

    private void HandleGameOver()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    private void OnOptionsClicked()
    {
        // 옵션 창이 일시정지 창을 가렸다가, 닫으면 일시정지 창이 자동으로 다시 보임
        if (ui != null) ui.OpenOptions();
    }

    private void OnMainMenuClicked()
    {
        // 멈춘 상태 그대로 검정 페이드 후 메인화면으로 (씬 로드 직전에 시간 복구)
        if (UIManager.Instance != null) UIManager.Instance.OnToMenuClicked();
    }
}
