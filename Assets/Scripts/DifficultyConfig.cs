using UnityEngine;

/// <summary>
/// 거리(m) 기반 난이도 구간 조회.
/// 실제 수치는 DifficultyProfile 에셋(인스펙터)에 있고,
/// GameManager 가 Awake 에서 SetProfile 로 넘겨줍니다.
/// </summary>
public static class DifficultyConfig
{
    [System.Serializable]
    public struct TierData
    {
        public string zoneName;
        public float minDistance;
        public float scrollSpeed;
        public float verticalSpeed;
        public float spawnIntervalMin;
        public float spawnIntervalMax;
        public float gapSizeMin;
        public float gapSizeMax;
        public float obstacleHeightMin;
        public float obstacleHeightMax;
        public bool doubleObstacles;
        public bool corridors;
        public bool zigzag;
        public bool randomMix;
    }

    private static DifficultyProfile profile;
    private static bool warned;

    public static void SetProfile(DifficultyProfile p)
    {
        profile = p;
        warned = false;
    }

    public static bool HasProfile => profile != null && profile.tiers != null && profile.tiers.Count > 0;

    /// <summary>구간 개수</summary>
    public static int TierCount => HasProfile ? profile.tiers.Count : 0;

    /// <summary>i 번째 구간 (minDistance 오름차순)</summary>
    public static TierData GetTierAt(int index)
    {
        if (!HasProfile) return Missing();
        return profile.tiers[Mathf.Clamp(index, 0, profile.tiers.Count - 1)];
    }

    /// <summary>
    /// 주어진 거리에 해당하는 난이도 구간 데이터를 반환합니다.
    /// </summary>
    public static TierData GetTier(float distance)
    {
        if (!HasProfile) return Missing();

        var tiers = profile.tiers;
        TierData result = tiers[0];
        for (int i = tiers.Count - 1; i >= 0; i--)
        {
            if (distance >= tiers[i].minDistance)
            {
                result = tiers[i];
                break;
            }
        }
        return result;
    }

    private static TierData Missing()
    {
        if (!warned)
        {
            Debug.LogError("[DifficultyConfig] DifficultyProfile 이 없습니다. GameManager 인스펙터에 DifficultyProfile 에셋을 할당하세요.");
            warned = true;
        }
        return new TierData { zoneName = "" };
    }
}
