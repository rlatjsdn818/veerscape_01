using System;
using UnityEngine;

/// <summary>
/// 현재 선택된 플레이어 스킨을 보관/저장(PlayerPrefs)하는 매니저.
/// 씬의 매니저 오브젝트에 붙이고 인스펙터에서 database 를 할당하세요.
/// </summary>
public class PlayerSkinManager : MonoBehaviour
{
    public static PlayerSkinManager Instance { get; private set; }

    private const string PrefKey = "SelectedPlayerSkin";

    [Tooltip("플레이어 스킨 데이터 에셋")]
    public PlayerSkinDatabase database;

    /// <summary>스킨이 바뀌었을 때 (새 스킨 ID)</summary>
    public event Action<string> OnSkinChanged;

    public string CurrentSkinId { get; private set; } = PlayerSkinDatabase.DefaultSkinId;

    public Sprite CurrentSprite => database != null ? database.GetSprite(CurrentSkinId) : null;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Load();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Load()
    {
        string saved = PlayerPrefs.GetString(PrefKey, PlayerSkinDatabase.DefaultSkinId);
        // 저장된 스킨이 삭제되었으면 기본으로
        CurrentSkinId = (database != null && database.Contains(saved)) ? saved : PlayerSkinDatabase.DefaultSkinId;
    }

    public void SelectSkin(string id)
    {
        if (database == null) return;
        if (!database.Contains(id)) id = PlayerSkinDatabase.DefaultSkinId;
        if (id == CurrentSkinId) return;

        CurrentSkinId = id;
        PlayerPrefs.SetString(PrefKey, id);
        PlayerPrefs.Save();
        OnSkinChanged?.Invoke(id);
    }

    public bool IsSelected(string id) => CurrentSkinId == id;
}
