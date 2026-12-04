using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 플레이 화면의 Fever 게이지 (칸 수는 FeverSystem.maxGauge).
/// HUD 안의 빈 오브젝트에 붙이면 "FEVER" 글자와 칸들을 만들어 표시합니다.
/// Fever 중에는 칸들이 무지갯빛으로 빛나며 남은 시간만큼 줄어듭니다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FeverGaugeUI : MonoBehaviour
{
    [Tooltip("같은 줄에 맞출 HUD 텍스트 (예: DistanceText). 지정하면 그 높이에 가운데 정렬")]
    public RectTransform alignWith;
    public string label = "FEVER";
    public Vector2 cellSize = new Vector2(44f, 22f);
    public float cellSpacing = 8f;
    public float labelWidth = 130f;
    public Color emptyColor = new Color(1f, 1f, 1f, 0.18f);
    public Color filledColor = new Color(1f, 0.85f, 0.25f, 1f);

    private Image[] cells;
    private TMP_Text labelText;
    private FeverSystem fever;
    private int builtCount = -1;

    void Start()
    {
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnGaugeChanged += HandleGaugeChanged;
        Build(fever != null ? fever.maxGauge : 6);
        Refresh();
    }

    void OnDestroy()
    {
        if (fever != null) fever.OnGaugeChanged -= HandleGaugeChanged;
    }

    private void HandleGaugeChanged(int value, int max)
    {
        if (max != builtCount) Build(max);
        Refresh();
    }

    void Update()
    {
        // Fever 중 무지갯빛 흐름
        if (fever != null && fever.IsFever) Refresh();
    }

    private void Build(int count)
    {
        var rt = (RectTransform)transform;
        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        builtCount = count;

        float totalW = labelWidth + count * cellSize.x + (count - 1) * cellSpacing;
        rt.sizeDelta = new Vector2(totalW, Mathf.Max(cellSize.y, 50f));
        if (alignWith != null)
        {
            rt.anchorMin = alignWith.anchorMin;
            rt.anchorMax = alignWith.anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, alignWith.anchoredPosition.y);
        }

        // 글자
        TMP_Text fontSource = alignWith != null ? alignWith.GetComponent<TMP_Text>() : null;
        var labelGO = new GameObject("Label", typeof(RectTransform));
        labelGO.layer = gameObject.layer;
        var lrt = (RectTransform)labelGO.transform;
        lrt.SetParent(transform, false);
        lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
        lrt.pivot = new Vector2(0f, 0.5f);
        lrt.sizeDelta = new Vector2(labelWidth, 50f);
        lrt.anchoredPosition = Vector2.zero;
        labelText = labelGO.AddComponent<TextMeshProUGUI>();
        if (fontSource != null) { labelText.font = fontSource.font; labelText.fontSize = fontSource.fontSize * 0.8f; }
        else labelText.fontSize = 30f;
        labelText.text = label;
        labelText.alignment = TextAlignmentOptions.Left;
        labelText.raycastTarget = false;

        // 칸
        cells = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Cell" + i, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var crt = (RectTransform)go.transform;
            crt.SetParent(transform, false);
            crt.anchorMin = crt.anchorMax = new Vector2(0f, 0.5f);
            crt.pivot = new Vector2(0f, 0.5f);
            crt.sizeDelta = cellSize;
            crt.anchoredPosition = new Vector2(labelWidth + i * (cellSize.x + cellSpacing), 0f);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            cells[i] = img;
        }
    }

    private void Refresh()
    {
        if (cells == null) return;
        int filled = fever != null ? fever.Gauge : 0;
        bool isFever = fever != null && fever.IsFever;
        if (isFever) filled = Mathf.CeilToInt(fever.FeverRemaining01 * cells.Length);

        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == null) continue;
            if (i >= filled) { cells[i].color = emptyColor; continue; }
            cells[i].color = isFever
                ? Color.HSVToRGB(Mathf.Repeat(Time.time * 1.2f + i * 0.12f, 1f), 0.7f, 1f)
                : filledColor;
        }

        if (labelText != null)
            labelText.color = isFever ? Color.HSVToRGB(Mathf.Repeat(Time.time * 1.2f, 1f), 0.6f, 1f) : Color.white;
    }
}
