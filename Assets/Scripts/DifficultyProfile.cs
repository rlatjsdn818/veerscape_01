using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 거리 기반 난이도 구간 데이터 (인스펙터에서 밸런스 조절).
/// GameManager 에 할당하면 DifficultyConfig.GetTier 가 이 값을 사용합니다.
/// 구간은 minDistance 오름차순이어야 합니다.
/// </summary>
[CreateAssetMenu(fileName = "DifficultyProfile", menuName = "Veerscape/Difficulty Profile")]
public class DifficultyProfile : ScriptableObject
{
    public List<DifficultyConfig.TierData> tiers = new List<DifficultyConfig.TierData>();

    private void OnValidate()
    {
        tiers.Sort((a, b) => a.minDistance.CompareTo(b.minDistance));
    }
}
