using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 옵션 창의 "데이터 초기화" 버튼. 확인 창에서 OK 를 누르면 저장된 모든 데이터(샤드, 구매/장착 아이템,
/// 쉴드, 최고 기록, 리더보드, 키 설정, 볼륨)를 지우고 메인화면으로 돌아갑니다.
/// </summary>
public class DataResetUI : MonoBehaviour
{
    [Tooltip("데이터 초기화 버튼 (옵션 창 안)")]
    public Button resetDataButton;
    [TextArea]
    public string confirmMessage = "정말 모든 데이터를 초기화하시겠습니까?\n<size=70%>샤드, 구매한 아이템, 기록, 설정이 모두 삭제됩니다.</size>";

    void Start()
    {
        if (resetDataButton != null) resetDataButton.onClick.AddListener(OnResetClicked);
    }

    private void OnResetClicked() => ConfirmDialog.Show(confirmMessage, ResetAllData);

    private void ResetAllData()
    {
        PlayerPrefs.DeleteAll();

        // 메모리에 남아 있는 값도 기본으로 (씬을 다시 불러와도 유지되는 static 캐시)
        Shop.ResetOwned();
        TrailStyleManager.Select(TrailStyles.Default);
        PlayerOutlineManager.Select(PlayerOutlines.Default);
        ClickEffectManager.Select(ClickEffects.Default);
        if (PlayerSkinManager.Instance != null) PlayerSkinManager.Instance.SelectSkin(PlayerSkinDatabase.DefaultSkinId);
        if (KeybindManager.HasInstance) KeybindManager.Instance.ResetToDefaults();
        if (GameManager.Instance != null) GameManager.Instance.ResetBestDistance();
        if (LeaderboardManager.Instance != null) LeaderboardManager.Instance.ClearLeaderboard();
        PlayerPrefs.Save();

        // 깨끗한 상태로 메인화면 다시 불러오기 (검정 페이드)
        if (UIManager.Instance != null) UIManager.Instance.OnToMenuClicked();
    }
}
