using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 배경음악(BGM) 전용 매니저.
/// - 인스펙터에서 AudioClip을 지정하면 자동으로 루프 재생.
/// - 타이틀/게임 시작 시 FadeIn.
/// - 게임 오버(죽음) 시 FadeOut 후 정지.
/// - 재시작/타이틀 복귀 시 다시 FadeIn.
/// - 단계(zone)별 전용 곡이 있으면 그 단계에 들어갈 때 페이드로 교체 (예: VOID → Rotting Flesh Ambience).
/// - Fever 중에는 Fever 전용 곡을 틀고, 끝나면 지금 단계 곡으로 돌아감.
/// </summary>
public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    [Header("Audio Clip")]
    [Tooltip("재생할 배경음악 클립")]
    public AudioClip bgmClip;

    [System.Serializable]
    public class ZoneTrack
    {
        [Tooltip("단계 이름 (DifficultyProfile 의 zoneName)")]
        public string zoneName;
        public AudioClip clip;
    }

    [Header("Zone Tracks")]
    [Tooltip("이 단계에 들어가면 기본 BGM 대신 재생할 곡")]
    public List<ZoneTrack> zoneTracks = new List<ZoneTrack>();
    [Tooltip("단계 곡 전환 시간 (초, 앞 절반 페이드아웃 + 뒤 절반 페이드인)")]
    public float zoneFadeDuration = 2f;

    [Header("Fever Track")]
    [Tooltip("Fever 동안 재생할 곡 (비우면 단계 곡 그대로)")]
    public AudioClip feverClip;
    [Tooltip("Fever 곡으로 들어가고 나올 때 전환 시간 (초)")]
    public float feverFadeDuration = 0.6f;

    [Header("Volume")]
    [Tooltip("배경음악 최대 볼륨")]
    [Range(0f, 1f)]
    public float maxVolume = 1f;

    [Header("Fade Settings")]
    [Tooltip("페이드 인/아웃 시간 (초)")]
    public float fadeDuration = 1.0f;

    private AudioSource audioSource;
    private Coroutine currentFade; // 페이드 코루틴만 추적 (다른 코루틴 영향 없음)
    private string currentZone;    // 지금 단계 (Fever 가 끝나면 이 단계 곡으로 돌아감)
    private FeverSystem fever;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.volume = 0f;
        if (bgmClip != null) audioSource.clip = bgmClip;

        // 저장된 BGM 볼륨 불러오기 (기본값 1f)
        maxVolume = PlayerPrefs.GetFloat("BGMVolume", 1f);
    }

    /// <summary>
    /// 외부(옵션 UI 등)에서 실시간으로 BGM 볼륨을 조절할 때 호출
    /// </summary>
    public void SetVolume(float volume)
    {
        maxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat("BGMVolume", maxVolume);

        // 현재 재생 중이고 페이드가 끝난 상태라면 즉시 볼륨 반영
        if (audioSource != null && audioSource.isPlaying && currentFade == null)
        {
            audioSource.volume = maxVolume;
        }
    }

    void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        SubscribeToGameManager();
    }

    void Start()
    {
        SubscribeToGameManager();
    }

    private void SubscribeToGameManager()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnGameStart += HandleGameStart;
            gm.OnGameOver -= HandleGameOver;
            gm.OnGameOver += HandleGameOver;
            gm.OnZoneChanged -= HandleZoneChanged;
            gm.OnZoneChanged += HandleZoneChanged;
        }

        if (fever != null) fever.OnFeverChanged -= HandleFeverChanged;
        fever = FeverSystem.Instance;
        if (fever != null) fever.OnFeverChanged += HandleFeverChanged;
    }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart -= HandleGameStart;
            gm.OnGameOver -= HandleGameOver;
            gm.OnZoneChanged -= HandleZoneChanged;
        }
        if (fever != null) fever.OnFeverChanged -= HandleFeverChanged;
    }

    void HandleGameStart()
    {
        currentZone = null;
        // 이전 판이 단계 곡(VOID 등)에서 끝났으면 기본 BGM 으로 되돌림
        if (bgmClip != null && audioSource.clip != bgmClip)
        {
            if (currentFade != null) StopCoroutine(currentFade);
            currentFade = null;
            audioSource.Stop();
            audioSource.volume = 0f;
            audioSource.clip = bgmClip;
        }
        FadeIn();
    }

    void HandleZoneChanged(string zoneName)
    {
        currentZone = zoneName;
        var gm = GameManager.Instance;
        if (gm != null && gm.CurrentState != GameManager.GameState.Playing) return;
        if (fever != null && fever.IsFever && feverClip != null) return; // Fever 중엔 Fever 곡 유지, 끝나면 이 단계 곡으로
        SwitchTo(ClipForZone(zoneName), zoneFadeDuration);
    }

    void HandleFeverChanged(bool on)
    {
        if (feverClip == null) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.CurrentState != GameManager.GameState.Playing) return;
        SwitchTo(on ? feverClip : ClipForZone(currentZone), feverFadeDuration);
    }

    private AudioClip ClipForZone(string zoneName)
    {
        if (string.IsNullOrEmpty(zoneName)) return bgmClip;
        foreach (var t in zoneTracks)
        {
            if (t != null && t.clip != null && string.Equals(t.zoneName, zoneName, System.StringComparison.OrdinalIgnoreCase))
                return t.clip;
        }
        return bgmClip;
    }

    /// <summary>현재 곡을 페이드아웃하고 다른 곡으로 페이드인 (같은 곡이면 무시)</summary>
    public void SwitchTo(AudioClip clip, float duration)
    {
        if (clip == null) return;
        if (audioSource.clip == clip && audioSource.isPlaying) return;
        if (currentFade != null) StopCoroutine(currentFade);
        currentFade = StartCoroutine(Crossfade(clip, duration));
    }

    private IEnumerator Crossfade(AudioClip clip, float duration)
    {
        float half = Mathf.Max(0.01f, duration * 0.5f);
        if (audioSource.isPlaying)
        {
            float startVol = audioSource.volume;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                audioSource.volume = Mathf.Lerp(startVol, 0f, t / half);
                yield return null;
            }
        }
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.volume = 0f;
        audioSource.Play();

        float e = 0f;
        while (e < half)
        {
            e += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(0f, maxVolume, e / half);
            yield return null;
        }
        audioSource.volume = maxVolume;
        currentFade = null;
    }

    void HandleGameOver()
    {
        // 즉시 정지
        if (currentFade != null) StopCoroutine(currentFade);
        currentFade = null;
        audioSource.Stop();
        audioSource.volume = 0f;
    }

    /// <summary>
    /// 볼륨을 0 → maxVolume 로 서서히 올리면서 재생
    /// </summary>
    public void FadeIn()
    {
        if (bgmClip == null) return;
        if (!audioSource.isPlaying)
        {
            audioSource.clip = bgmClip;
            audioSource.Play();
        }
        // 이전 페이드만 중단 (다른 코루틴에 영향 없음)
        if (currentFade != null) StopCoroutine(currentFade);
        currentFade = StartCoroutine(FadeVolume(audioSource.volume, maxVolume, fadeDuration));
    }

    /// <summary>
    /// 볼륨을 현재 → 0 로 서서히 낮춘 뒤 정지
    /// </summary>
    public void FadeOut()
    {
        if (!audioSource.isPlaying) return;
        if (currentFade != null) StopCoroutine(currentFade);
        currentFade = StartCoroutine(FadeOutAndStop(fadeDuration));
    }

    private IEnumerator FadeVolume(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        audioSource.volume = to;
        currentFade = null;
    }

    private IEnumerator FadeOutAndStop(float duration)
    {
        float startVol = audioSource.volume;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(startVol, 0f, elapsed / duration);
            yield return null;
        }
        audioSource.volume = 0f;
        audioSource.Stop();
        currentFade = null;
    }
}
