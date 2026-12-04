using System;
using UnityEngine;

/// <summary>
/// 소모형 아이템 "Shield" 보유 개수 (최대 5개). PlayerPrefs 에 저장됩니다.
/// 상점에서 사면 바로 장착(보유 = 장착)되고, 장애물에 부딪혀 막아낼 때마다 1개 소모됩니다.
/// </summary>
public static class ShieldInventory
{
    private const string PrefKey = "ShieldCount";
    public const int Max = 5;

    /// <summary>보유(장착) 개수가 바뀌었을 때 (새 개수)</summary>
    public static event Action<int> OnChanged;

    public static int Count => Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, Max);
    public static bool IsFull => Count >= Max;

    /// <summary>최대치가 아니고 샤드가 충분하면 구매 후 true</summary>
    public static bool TryBuy(int price)
    {
        if (IsFull) return false;
        if (!Wallet.TrySpend(price)) return false;
        Set(Count + 1);
        return true;
    }

    /// <summary>1개 소모. 보유 중이 아니면 false</summary>
    public static bool TryConsume()
    {
        if (Count <= 0) return false;
        Set(Count - 1);
        return true;
    }

    public static void ResetCount() => Set(0);

    private static void Set(int value)
    {
        PlayerPrefs.SetInt(PrefKey, Mathf.Clamp(value, 0, Max));
        PlayerPrefs.Save();
        OnChanged?.Invoke(Count);
    }
}
