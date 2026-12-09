using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 커스터마이즈 상점 가격 데이터.
/// 기본 공 / 기본 트레일("default")은 항상 무료.
/// 목록에 없는 항목은 카테고리 기본 가격을 사용합니다.
/// </summary>
[CreateAssetMenu(fileName = "ShopData", menuName = "Veerscape/Shop Data")]
public class ShopData : ScriptableObject
{
    public enum Category { Ball, Trail, Outline, Input }

    [System.Serializable]
    public class PriceEntry
    {
        public Category category;
        [Tooltip("스킨/트레일 ID (예: 공3, fire)")]
        public string id;
        [Min(0)] public int price;
    }

    [Header("Default Prices")]
    [Min(0)] public int defaultBallPrice = 100;
    [Min(0)] public int defaultTrailPrice = 200;
    [Min(0)] public int defaultOutlinePrice = 60;
    [Tooltip("클릭 파티클 (INPUT 탭) 기본 가격")]
    [Min(0)] public int defaultInputPrice = 100;

    [Header("Items")]
    [Tooltip("쉴드 1개 가격 (최대 5개 보유)")]
    [Min(0)] public int shieldPrice = 40;

    [Header("Overrides (개별 가격)")]
    public List<PriceEntry> prices = new List<PriceEntry>();

    // 목록 맨 첫 번째 항목(기본 공 / 기본 트레일)의 ID. 이것만 무료.
    public const string FreeId = "default";

#if UNITY_EDITOR || DEBUG
    [ContextMenu("Reset Owned Items (테스트용 보유 초기화)")]
    private void ResetOwnedItems()
    {
        Shop.ResetOwned();
        ShieldInventory.ResetCount();
    }
#endif

    public int GetPrice(Category category, string id)
    {
        if (string.IsNullOrEmpty(id) || id == FreeId) return 0;
        for (int i = 0; i < prices.Count; i++)
        {
            var p = prices[i];
            if (p != null && p.category == category && p.id == id) return p.price;
        }
        switch (category)
        {
            case Category.Ball: return defaultBallPrice;
            case Category.Trail: return defaultTrailPrice;
            case Category.Input: return defaultInputPrice;
            default: return defaultOutlinePrice;
        }
    }
}
