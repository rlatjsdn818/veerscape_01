using UnityEngine;

/// <summary>
/// 지정한 단계에서만 보이는 패럴랙스 레이어 (예: INVERSION 천장 가시).
/// ParallaxLayer 가 붙은 오브젝트에 같이 붙이면, 해당 단계에 들어갈 때 서서히 나타나고 나갈 때 사라집니다.
/// </summary>
[RequireComponent(typeof(ParallaxLayer))]
public class ZoneOnlyLayer : MonoBehaviour
{
    [Tooltip("이 레이어를 보여줄 단계 이름들 (DifficultyProfile 의 zoneName)")]
    public string[] zones = { "INVERSION" };
    [Tooltip("나타나고 사라지는 시간 (초)")]
    public float fadeTime = 0.1f; // 단계 전환 회색 화면에 가려진 동안 바로 바뀌도록 짧게

    private ParallaxLayer layer;
    private float alpha = -1f;

    void Awake()
    {
        layer = GetComponent<ParallaxLayer>();
    }

    void LateUpdate()
    {
        float target = InZone() ? 1f : 0f;
        if (alpha < 0f) alpha = target; // 첫 프레임은 바로 적용
        else alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        layer.SetTint(new Color(1f, 1f, 1f, alpha));
        foreach (var r in layer.GetRenderers()) r.enabled = alpha > 0.001f;
    }

    private bool InZone()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.CurrentState == GameManager.GameState.Title || !DifficultyConfig.HasProfile) return false;
        string zone = DifficultyConfig.GetTier(gm.Distance).zoneName;
        foreach (var z in zones) if (z == zone) return true;
        return false;
    }
}
