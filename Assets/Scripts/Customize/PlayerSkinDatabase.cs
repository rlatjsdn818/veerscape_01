using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 공 스킨 데이터 에셋.
/// - defaultSprite: 기본 공 (항상 목록 첫 칸)
/// - skins: 커스터마이즈 전용 공 스프라이트 목록
/// 스킨 목록은 코드에 하드코딩하지 않습니다.
/// 인스펙터에서 Skin Folder 에 폴더(예: Assets/Sprites/1x)를 지정하면
/// 해당 폴더의 스프라이트가 자동으로 수집됩니다 (Refresh 버튼 / 폴더 변경 시 자동 갱신).
/// 직접 손으로 목록을 편집해도 됩니다 (autoRefresh 를 끄면 수동 편집 유지).
/// </summary>
[CreateAssetMenu(fileName = "PlayerSkinDatabase", menuName = "Veerscape/Player Skin Database")]
public class PlayerSkinDatabase : ScriptableObject
{
    [System.Serializable]
    public class SkinEntry
    {
        [Tooltip("저장용 고유 ID (기본값: 스프라이트 이름). 바꾸면 기존 저장된 선택이 풀립니다.")]
        public string id;
        public Sprite sprite;
    }

    public const string DefaultSkinId = "default";

    [Header("Default")]
    [Tooltip("기본 공 스프라이트 (예: Assets/Sprites/공.png)")]
    public Sprite defaultSprite;

[Header("Auto Collect (Editor)")]
    [Tooltip("커스터마이즈 스프라이트가 들어있는 폴더. 인스펙터의 Skin Folder 칸에 폴더를 드래그하세요.")]
    public string skinFolderPath = "";
    [Tooltip("폴더 안 스프라이트가 추가/삭제되면 목록을 자동으로 다시 수집")]
    public bool autoRefresh = true;

    [Header("Skins")]
    public List<SkinEntry> skins = new List<SkinEntry>();

    public int Count => skins.Count;

    public SkinEntry Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < skins.Count; i++)
        {
            if (skins[i] != null && skins[i].id == id) return skins[i];
        }
        return null;
    }

    public bool Contains(string id) => id == DefaultSkinId || Find(id) != null;

    /// <summary>ID에 해당하는 스프라이트. 기본이거나 못 찾으면 defaultSprite.</summary>
    public Sprite GetSprite(string id)
    {
        var entry = Find(id);
        return (entry != null && entry.sprite != null) ? entry.sprite : defaultSprite;
    }
}
