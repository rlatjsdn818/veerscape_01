using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Fever 가 시작되는 순간 소리와 함께 화면 가운데에 무지개색 "FEVER!" 문구를 크게 띄웠다가 페이드아웃합니다.
/// 문구 오브젝트(TMP 텍스트)는 씬의 Canvas 에 두고 Text 에 연결하세요. GameManagers 에 붙이면 됩니다.
/// </summary>
public class FeverAnnounce : MonoBehaviour
{
    public TMP_Text text;
    public AudioClip sound;
    [Range(0f, 1f)] public float volume = 1f;

    [Header("Animation")]
    [Tooltip("커지며 튀어나오는 시간")]
    public float popTime = 0.18f;
    [Tooltip("다 보인 채로 머무는 시간")]
    public float holdTime = 0.6f;
    [Tooltip("사라지는 시간")]
    public float fadeTime = 0.6f;
    [Tooltip("튀어나올 때 최대 크기 배율")]
    public float popScale = 1.35f;
    [Tooltip("무지개 색이 흘러가는 속도")]
    public float rainbowSpeed = 1.5f;

    private FeverSystem fever;
    private Coroutine routine;

    void Start()
    {
        if (text != null) text.gameObject.SetActive(false);
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnFeverChanged += HandleFever;
    }

    void OnDestroy()
    {
        if (fever != null) fever.OnFeverChanged -= HandleFever;
    }

    private void HandleFever(bool on)
    {
        if (!on) return;
        if (sound != null && SFXManager.Instance != null) SFXManager.Instance.PlayClip(sound, volume);
        if (text == null) return;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Show());
    }

    private IEnumerator Show()
    {
        text.gameObject.SetActive(true);
        var t = text.transform;
        float total = popTime + holdTime + fadeTime;
        float time = 0f;
        while (time < total)
        {
            time += Time.unscaledDeltaTime;

            // 크기: 0 → popScale → 1 (튀어나오는 느낌)
            float s;
            if (time < popTime)
            {
                float p = time / popTime;
                s = Mathf.Lerp(0.3f, popScale, 1f - (1f - p) * (1f - p));
            }
            else s = Mathf.Lerp(popScale, 1f, Mathf.Clamp01((time - popTime) / 0.15f));
            t.localScale = Vector3.one * s;

            float alpha = time < popTime + holdTime ? 1f : 1f - Mathf.Clamp01((time - popTime - holdTime) / fadeTime);
            ApplyRainbow(alpha);
            yield return null;
        }
        text.gameObject.SetActive(false);
        routine = null;
    }

    /// <summary>글자마다 색상을 조금씩 다르게 해서 무지개가 흘러가게</summary>
    private void ApplyRainbow(float alpha)
    {
        text.ForceMeshUpdate();
        var info = text.textInfo;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;
            float h = Mathf.Repeat(Time.unscaledTime * rainbowSpeed + i * 0.12f, 1f);
            Color32 c = Color.HSVToRGB(h, 0.9f, 1f);
            c.a = (byte)(alpha * 255);
            var cols = info.meshInfo[ch.materialReferenceIndex].colors32;
            for (int v = 0; v < 4; v++) cols[ch.vertexIndex + v] = c;
        }
        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }
}
