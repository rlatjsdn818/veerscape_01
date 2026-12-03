using System;
using UnityEngine;

/// <summary>
/// 영구 재화(샤드 = 코인) 지갑. PlayerPrefs 에 저장됩니다.
/// 인게임에서 먹은 샤드가 쌓이고, 커스터마이즈 구매에 사용됩니다.
/// </summary>
public static class Wallet
{
    // 기존 누적 샤드 저장 키를 그대로 사용 (이미 모은 샤드 유지)
    private const string PrefKey = "VeerscapeShards";

    /// <summary>보유량이 바뀌었을 때 (새 보유량)</summary>
    public static event Action<int> OnChanged;

    public static int Balance => PlayerPrefs.GetInt(PrefKey, 0);

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        Set(Balance + amount, false);
    }

    /// <summary>보유량이 충분하면 차감하고 true</summary>
    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Balance < amount) return false;
        Set(Balance - amount, true);
        return true;
    }

    private static void Set(int value, bool saveNow)
    {
        PlayerPrefs.SetInt(PrefKey, Mathf.Max(0, value));
        if (saveNow) PlayerPrefs.Save();
        OnChanged?.Invoke(value);
    }
}
