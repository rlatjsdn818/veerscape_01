using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 단계(Zone)별 배경 연출 데이터. 배경(산 레이어, 구름, 하늘)에만 적용되고
/// 장애물/플레이어/UI 는 건드리지 않습니다.
/// 단계 이름은 DifficultyConfig 의 zoneName 과 같아야 합니다.
/// 색은 원래 색에 곱해지는 값입니다 (흰색 = 원래 모습 그대로).
/// </summary>
[CreateAssetMenu(fileName = "ZoneVisualProfile", menuName = "Veerscape/Zone Visual Profile")]
public class ZoneVisualProfile : ScriptableObject
{
    [System.Serializable]
    public class ZoneVisual
    {
        public string zoneName;

        [Header("Background Color (원래 색에 곱해짐)")]
        [Tooltip("산 등 패럴랙스 배경 레이어 색")]
        public Color layerTint = Color.white;
        [Tooltip("하늘(카메라 배경색)")]
        public Color skyTint = Color.white;
        [Tooltip("구름 색 (알파 = 구름 투명도 배율)")]
        public Color cloudTint = Color.white;
        [Tooltip("BackgroundController 격자선 / 먼지 파티클 색")]
        public Color gridColor = Color.white;

        [Header("Layer Opacity (산 레이어 불투명도)")]
        [Tooltip("배경 산 레이어 불투명도 (1 = 원래대로, 0 = 안 보임)")]
        [Range(0f, 1f)] public float layerAlpha = 1f;

        [Header("Layer Sprite (산 레이어 교체, 선택)")]
        [Tooltip("지정하면 이 단계에서는 배경 산 레이어 이미지가 이것으로 바뀝니다")]
        public Sprite layerSprite;

        [Header("Decor (산 사이 장식 레이어: 송전탑 등)")]
        [Tooltip("체크하면 이 단계에서는 송전탑 같은 장식 레이어를 숨깁니다")]
        public bool hideDecor;

        [Header("Backdrop (배경 교체, 선택)")]
        [Tooltip("지정하면 이 단계에서는 이 이미지가 화면 전체 배경(하늘 자리)이 됩니다. Layer Sprite 가 비어 있으면 산 레이어는 숨겨집니다")]
        public Sprite backdrop;

        [Header("Unease (배경 밝기 일렁임)")]
        [Range(0f, 1f)] public float pulseAmount = 0f;
        [Tooltip("일렁임 속도 (초당 횟수)")]
        public float pulseSpeed = 0.5f;

        [Header("Glitch (배경만 깜빡임, 최대 간격 0 = 끔)")]
        public float glitchIntervalMin = 0f;
        public float glitchIntervalMax = 0f;
        [Range(0f, 1f)] public float glitchStrength = 0f;
    }

    [Tooltip("단계 전환 시 색이 바뀌는 데 걸리는 시간 (초)")]
    public float transitionDuration = 1.5f;

    public List<ZoneVisual> zones = new List<ZoneVisual>();

    public ZoneVisual Find(string zoneName)
    {
        if (string.IsNullOrEmpty(zoneName)) return null;
        return zones.Find(z => z != null && string.Equals(z.zoneName, zoneName, System.StringComparison.OrdinalIgnoreCase));
    }

    public ZoneVisual First => zones.Count > 0 ? zones[0] : null;
}
