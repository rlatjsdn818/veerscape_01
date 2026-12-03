using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 커스터마이즈 항목 소유/구매 처리.
/// 목록의 맨 첫 번째(기본 공 / 기본 트레일)만 처음부터 보유, 나머지는 샤드로 구매.
/// 보유 목록은 PlayerPrefs 한 키에 저장됩니다.
/// </summary>
public static class Shop
{
    private const string PrefKey = "ShopOwnedItems";

    /// <summary>무언가를 새로 구매했을 때 (또는 초기화했을 때)</summary>
    public static event Action OnOwnershipChanged;

    private static HashSet<string> owned;

    private static string Key(ShopData.Category c, string id) => c + ":" + id;

    private static HashSet<string> Owned
    {
        get
        {
            if (owned == null)
            {
                owned = new HashSet<string>();
                string saved = PlayerPrefs.GetString(PrefKey, "");
                if (!string.IsNullOrEmpty(saved))
                    foreach (var k in saved.Split('|')) if (!string.IsNullOrEmpty(k)) owned.Add(k);
            }
            return owned;
        }
    }

    /// <summary>Domain Reload 를 끈 상태에서도 플레이마다 저장값을 다시 읽도록 초기화</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => owned = null;

    public static bool IsOwned(ShopData data, ShopData.Category c, string id)
    {
        if (data == null) return true;                 // 가격 데이터가 없으면 전부 무료
        if (data.GetPrice(c, id) <= 0) return true;    // 기본 항목 / 가격 0
        return Owned.Contains(Key(c, id));
    }

    /// <summary>이미 보유했거나 구매에 성공하면 true</summary>
    public static bool TryBuy(ShopData data, ShopData.Category c, string id)
    {
        if (IsOwned(data, c, id)) return true;
        if (!Wallet.TrySpend(data.GetPrice(c, id))) return false;
        Owned.Add(Key(c, id));
        Save();
        OnOwnershipChanged?.Invoke();
        return true;
    }

    /// <summary>보유 목록 전체 초기화 (기본 항목만 남음)</summary>
    public static void ResetOwned()
    {
        Owned.Clear();
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerPrefs.Save();
        OnOwnershipChanged?.Invoke();
    }

    private static void Save()
    {
        PlayerPrefs.SetString(PrefKey, string.Join("|", Owned));
        PlayerPrefs.Save();
    }
}
