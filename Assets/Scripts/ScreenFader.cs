using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 검정 화면 페이드 전환. 씬에 붙일 필요 없이 처음 쓸 때 스스로 만들어지고, 씬을 다시 불러와도 유지됩니다.
/// 사용: ScreenFader.FadeOutAndLoad(buildIndex) → 검정으로 페이드 아웃 → 씬 로드 → 페이드 인
/// </summary>
public class ScreenFader : MonoBehaviour
{
    public static float FadeOutDuration = 0.4f;
    public static float FadeInDuration = 0.5f;
    // 패널 전환(옵션 / 상점 / 리더보드 / 일시정지 / 게임 시작)용 짧은 페이드
    public static float PanelFadeOutDuration = 0.18f;
    public static float PanelFadeInDuration = 0.22f;

    private static ScreenFader instance;
    private Image overlay;
    private bool busy;

    public static bool IsBusy => instance != null && instance.busy;

    private static ScreenFader Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("ScreenFader");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ScreenFader>();
            instance.Build();
            return instance;
        }
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // 모든 UI 위
        gameObject.AddComponent<GraphicRaycaster>(); // 전환 중 클릭 막기

        var imgGO = new GameObject("Black", typeof(RectTransform));
        imgGO.transform.SetParent(transform, false);
        var r = (RectTransform)imgGO.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        overlay = imgGO.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0f);
        overlay.raycastTarget = false;
    }

    /// <summary>검정으로 페이드 아웃 → 씬 로드 → 페이드 인</summary>
    public static void FadeOutAndLoad(int buildIndex, Action beforeLoad = null)
    {
        if (IsBusy) return;
        Instance.StartCoroutine(Instance.Run(buildIndex, beforeLoad));
    }

    /// <summary>
    /// 검정으로 페이드 아웃 → action 실행(패널 전환) → 페이드 인.
    /// 이미 전환 중이면(전환 안에서 또 패널을 바꾸는 경우 등) 바로 실행합니다.
    /// </summary>
    public static void Transition(Action action)
    {
        if (action == null) return;
        if (IsBusy) { action(); return; }
        Instance.StartCoroutine(Instance.RunTransition(action));
    }

    private IEnumerator RunTransition(Action action)
    {
        busy = true;
        overlay.raycastTarget = true;
        yield return Fade(0f, 1f, PanelFadeOutDuration);
        try { action(); }
        catch (Exception e) { Debug.LogException(e); }
        yield return null; // 새 패널이 한 프레임 그려진 뒤 밝아지게
        yield return Fade(1f, 0f, PanelFadeInDuration);
        overlay.raycastTarget = false;
        busy = false;
    }

    private IEnumerator Run(int buildIndex, Action beforeLoad)
    {
        busy = true;
        overlay.raycastTarget = true;
        yield return Fade(0f, 1f, FadeOutDuration);

        beforeLoad?.Invoke();
        var op = SceneManager.LoadSceneAsync(buildIndex);
        while (op != null && !op.isDone) yield return null;
        yield return null; // 새 씬의 첫 프레임(타이틀 세팅)이 끝난 뒤

        yield return Fade(1f, 0f, FadeInDuration);
        overlay.raycastTarget = false;
        busy = false;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f); // 로딩 직후 긴 프레임에 페이드가 건너뛰어지지 않게
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            overlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k));
            yield return null;
        }
        overlay.color = new Color(0f, 0f, 0f, to);
    }
}
