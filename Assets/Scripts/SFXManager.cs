using UnityEngine;

/// <summary>
/// 에디터에서 직접 오디오 클립을 할당받아 재생하는 사운드 매니저
/// </summary>
public class SFXManager : MonoBehaviour
{
    public static SFXManager Instance { get; private set; }

    [Header("Audio Source")]
    [Tooltip("이 오브젝트에 부착된 AudioSource를 자동으로 가져옵니다.")]
    private AudioSource audioSource;

    [Header("Audio Clips")]
    public AudioClip bounceClip;
    public AudioClip clickClip;
    public AudioClip nearMissClip;
    public AudioClip deathClip;
    [Tooltip("후반 단계(피 터지는 사망)에서 대신 나는 소리")]
    public AudioClip goreDeathClip;
    [Tooltip("날아오는 가시 경고(!) 소리")]
    public AudioClip warningClip;
    [Range(0f, 1f)] public float warningVolume = 0.8f;
    private bool skipNextDeathSound;
    public AudioClip shardClip;
    [Tooltip("상점에서 아이템을 샀을 때")]
    public AudioClip purchaseClip;
    [Tooltip("쉴드로 장애물을 부쉈을 때")]
    public AudioClip obstacleBreakClip;

    [Header("Volume")]
    [Range(0f, 1f)]
    public float sfxVolume = 1f;

    void Awake()
    {
        if (Instance != null && Instance != this) 
        { 
            Destroy(gameObject); 
            return; 
        }
        Instance = this;

        sfxVolume = PlayerPrefs.GetFloat("SFXVolume", 1f);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            Debug.LogWarning("[SFXManager] AudioSource 컴포넌트가 없습니다. 인스펙터에서 추가해주세요.");
        }

        StartCoroutine(SubscribeEvents());
    }

    /// <summary>
    /// 외부(옵션 UI 등)에서 SFX 볼륨을 조절할 때 호출
    /// </summary>
    public void SetVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat("SFXVolume", sfxVolume);
    }

    private System.Collections.IEnumerator SubscribeEvents()
    {
        // GameManager가 초기화될 때까지 1프레임 대기
        yield return null;
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnNearMiss -= HandleNearMiss;
            gm.OnGameOver -= HandleGameOver;
            gm.OnNearMiss += HandleNearMiss;
            gm.OnGameOver += HandleGameOver;
        }
    }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnNearMiss -= HandleNearMiss;
            gm.OnGameOver -= HandleGameOver;
        }
    }

    void HandleNearMiss(int combo)
    {
        if (audioSource == null || nearMissClip == null) return;
        audioSource.pitch = 1f + (combo - 1) * 0.15f; // 콤보당 음정 상승
        audioSource.PlayOneShot(nearMissClip, (0.5f + combo * 0.1f) * sfxVolume);
    }

    /// <summary>아무 효과음이나 SFX 볼륨에 맞춰 한 번 재생</summary>
    public void PlayClip(AudioClip clip, float volume = 1f)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clip, volume * sfxVolume);
    }

    public void PlayWarning()
    {
        if (audioSource == null || warningClip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(warningClip, warningVolume * sfxVolume);
    }

    /// <summary>피 터지는 사망 소리. 바로 뒤에 오는 기본 사망 소리는 생략</summary>
    public void PlayGoreDeath()
    {
        if (audioSource == null || goreDeathClip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(goreDeathClip, 1f * sfxVolume);
        skipNextDeathSound = true;
    }

    void HandleGameOver()
    {
        if (skipNextDeathSound) { skipNextDeathSound = false; return; }
        if (audioSource == null || deathClip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(deathClip, 0.7f * sfxVolume);
    }

    public void PlayBounce()
    {
        if (audioSource == null || bounceClip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(bounceClip, 0.3f * sfxVolume);
    }

    public void PlayClick()
    {
        if (audioSource == null || clickClip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clickClip, 0.2f * sfxVolume);
    }

    /// <summary>쉴드가 장애물을 막고 깨뜨릴 때</summary>
    public void PlayShieldBreak()
    {
        if (audioSource == null) return;
        if (obstacleBreakClip != null)
        {
            audioSource.pitch = Random.Range(0.95f, 1.05f);
            audioSource.PlayOneShot(obstacleBreakClip, 0.8f * sfxVolume);
            return;
        }
        // 미할당 시: 사망 소리를 높은 음으로
        var clip = deathClip != null ? deathClip : bounceClip;
        if (clip == null) return;
        audioSource.pitch = Random.Range(1.35f, 1.5f);
        audioSource.PlayOneShot(clip, 0.5f * sfxVolume);
    }

    /// <summary>상점 구매 성공 시 (purchaseClip 미할당 시 샤드 획득 소리)</summary>
    public void PlayPurchase()
    {
        if (audioSource == null) return;
        if (purchaseClip == null) { PlayShardCollect(); return; }
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(purchaseClip, 0.7f * sfxVolume);
    }

    public void PlayShardCollect()
    {
        if (audioSource == null) return;
        if (shardClip != null)
        {
            audioSource.pitch = Random.Range(0.95f, 1.05f);
            audioSource.PlayOneShot(shardClip, 0.45f * sfxVolume);
        }
        else if (clickClip != null)
        {
            // 미할당 시 경쾌한 고음 차임벨 느낌으로 clickClip 활용
            audioSource.pitch = Random.Range(1.6f, 1.85f);
            audioSource.PlayOneShot(clickClip, 0.35f * sfxVolume);
        }
    }
}
