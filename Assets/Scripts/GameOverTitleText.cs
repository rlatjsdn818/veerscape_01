using TMPro;
using UnityEngine;

/// <summary>
/// 특정 단계(기본: REALIZATION, UTOPIA)에서 죽으면 게임 오버 창의 "GAME OVER" 문구를
/// 아래 목록 중 하나로 무작위로 바꿉니다. 다른 단계에서는 원래 문구 그대로.
/// GameManagers 에 붙이고 Title Text 에 게임 오버 창의 제목 텍스트를 연결하세요.
/// </summary>
public class GameOverTitleText : MonoBehaviour
{
    public TMP_Text titleText;

    [Tooltip("이 단계에서 죽으면 문구를 바꿈")]
    public string[] zones = { "REALIZATION", "UTOPIA" };

    [Tooltip("무작위로 하나 골라 보여줄 문구들")]
    public string[] phrases =
    {
        "OVER.", "GIVE UP", "WHY", "WHERE IS IT", "GO BACK", "PAINFUL", "CANNOT STOP", "SO MUCH", "HELP"
    };

    private string defaultText;
    private GameManager gm;

    void Start()
    {
        if (titleText != null) defaultText = titleText.text;
        gm = GameManager.Instance;
        if (gm != null) gm.OnGameOver += HandleGameOver;
    }

    void OnDestroy()
    {
        if (gm != null) gm.OnGameOver -= HandleGameOver;
    }

    private void HandleGameOver()
    {
        if (titleText == null) return;
        bool special = InZone() && phrases != null && phrases.Length > 0;
        titleText.text = special ? phrases[Random.Range(0, phrases.Length)] : defaultText;
    }

    private bool InZone()
    {
        if (gm == null || zones == null || !DifficultyConfig.HasProfile) return false;
        string zone = DifficultyConfig.GetTier(gm.Distance).zoneName;
        foreach (var z in zones)
            if (string.Equals(z, zone, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
