using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// 게임 전체 상태 관리, 거리 추적, 부스트/무적 타이머, Near Miss 콤보.
/// 싱글턴 패턴으로 전역 접근.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Title, Playing, GameOver }

    [Header("Difficulty")]
    [Tooltip("거리 구간별 난이도 데이터 (Assets/Settings/DifficultyProfile)")]
    public DifficultyProfile difficultyProfile;

    [Header("Speed Settings")]
    [Tooltip("전방 이동(스크롤) 속도 배율. 기본값 1.0이며, 인스펙터에서 실시간으로 빠르게/느리게 조절할 수 있습니다.")]
    [Range(0.5f, 3f)]
    public float scrollSpeedMultiplier = 1.0f;

    // ── 상태 ──
    public GameState CurrentState { get; private set; } = GameState.Title;
    public float Distance { get; private set; }
    // 플레이어 입장 연출 중 여부 (배경 패럴랙스 정지용)
    public bool IsPlayerEntering { get; private set; }
    // 치트(디버그 스킵 등) 사용 여부 (사용 시 하이스코어 및 리더보드 반영 차단)
    public bool IsCheatUsed { get; private set; }
    public float BestDistance { get; private set; }
    public float CurrentScrollSpeed { get; private set; }
    // 일시정지 여부 (Playing 상태에서만 true 가 될 수 있음)
    public bool IsPaused { get; private set; }

    // ── 부스트 ──
    private float boostTimer;
    private float boostDuration = 0.5f;
    private float boostInitialAmount;
    private float boostSpeedAdd;

    // ── 무적 (Safety Window) ──
    public bool IsInvincible { get; private set; }
    /// <summary>Fever 모드 속도 배율 (FeverSystem 이 설정, 평소 1)</summary>
    public float FeverSpeedMultiplier { get; set; } = 1f;
    private float invincibilityTimer;

    // ── Near Miss 콤보 ──
    public int NearMissCombo { get; private set; }
    private float comboResetTimer;
    private const float COMBO_RESET_TIME = 2f;

    // ── 이벤트 ──
    public event Action OnGameStart;
    public event Action OnGameOver;
    public event Action<int> OnNearMiss;      // combo count
    public event Action<string> OnZoneChanged; // zone name
    public event Action<int> OnShardCollected; // total collected this run
    public event Action<bool> OnPauseChanged;  // paused?

    // ── 샤드(코인) ──
    public int ShardsCollected { get; private set; }
    /// <summary>영구 보유 샤드(코인) = Wallet.Balance</summary>
    public int TotalShards => Wallet.Balance;

    private string currentZoneName = "";

    // ── 활성 장애물 추적 ──
    public List<Obstacle> ActiveObstacles = new List<Obstacle>();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DifficultyConfig.SetProfile(difficultyProfile);
        Time.timeScale = 1f;
        BestDistance = PlayerPrefs.GetFloat("VeerscapeBest", 0f);
    }

    void Update()
    {
#if UNITY_EDITOR || DEBUG
        // [F9] 테스트용: 샤드(코인) +100
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Wallet.Add(100);
            Debug.Log($"[GameManager] (F9) Shards +100 → {Wallet.Balance}");
        }
#endif
        if (CurrentState != GameState.Playing) return;

        // 플레이어 화면 밖 등장 연출 중에는 이동 거리 증가 및 스크롤 속도를 0으로 유지 (배경 완전 정지)
        if (IsPlayerEntering)
        {
            CurrentScrollSpeed = 0f;
            return;
        }

        // 거리 갱신
        Distance += CurrentScrollSpeed * Time.deltaTime;

        // 난이도 구간 체크
        var tier = DifficultyConfig.GetTier(Distance);
        float baseSpeed = tier.scrollSpeed;

        if (tier.zoneName != currentZoneName)
        {
            currentZoneName = tier.zoneName;
            OnZoneChanged?.Invoke(currentZoneName);
        }

        // 부스트 감쇠 (급격한 단차 없이 매끄럽게 감속)
        if (boostTimer > 0f)
        {
            boostTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(boostTimer / Mathf.Max(0.001f, boostDuration));
            float smoothT = t * t * (3f - 2f * t); // SmoothStep 감쇠
            boostSpeedAdd = boostInitialAmount * smoothT;
            if (boostTimer <= 0f)
            {
                boostSpeedAdd = 0f;
            }
        }
        CurrentScrollSpeed = (baseSpeed * scrollSpeedMultiplier * FeverSpeedMultiplier) + boostSpeedAdd;

        // 무적 감쇠
        if (invincibilityTimer > 0f)
        {
            invincibilityTimer -= Time.deltaTime;
            if (invincibilityTimer <= 0f) IsInvincible = false;
        }

        // 콤보 리셋 타이머
        if (NearMissCombo > 0)
        {
            comboResetTimer -= Time.deltaTime;
            if (comboResetTimer <= 0f) NearMissCombo = 0;
        }

        CheckDebugZoneSkip();
    }

    #region Debug Zone Skip

    private void CheckDebugZoneSkip()
    {
        // PageUp: 다음 구간으로 즉시 스킵
        bool pageUp = Input.GetKeyDown(KeyCode.PageUp);
        // PageDown: 이전 구간으로 즉시 스킵
        bool pageDown = Input.GetKeyDown(KeyCode.PageDown);

#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null)
        {
            if (UnityEngine.InputSystem.Keyboard.current.pageUpKey.wasPressedThisFrame) pageUp = true;
            if (UnityEngine.InputSystem.Keyboard.current.pageDownKey.wasPressedThisFrame) pageDown = true;
        }
#endif

        if (pageUp)
        {
            JumpToNextZone();
        }
        else if (pageDown)
        {
            JumpToPreviousZone();
        }
    }

    private void JumpToNextZone()
    {
        IsCheatUsed = true;
        for (int i = 0; i < DifficultyConfig.TierCount; i++)
        {
            float d = DifficultyConfig.GetTierAt(i).minDistance;
            if (d > Distance + 1f)
            {
                Distance = d;
                Debug.Log($"[Debug/Cheat] Jumped forward to Zone: {DifficultyConfig.GetTier(Distance).zoneName} ({Distance}m) - Highscore disabled");
                return;
            }
        }
    }

    private void JumpToPreviousZone()
    {
        IsCheatUsed = true;
        for (int i = DifficultyConfig.TierCount - 1; i >= 0; i--)
        {
            float d = DifficultyConfig.GetTierAt(i).minDistance;
            if (d < Distance - 1f)
            {
                Distance = d;
                Debug.Log($"[Debug/Cheat] Jumped backward to Zone: {DifficultyConfig.GetTier(Distance).zoneName} ({Distance}m) - Highscore disabled");
                return;
            }
        }
        Distance = 0f;
    }
    #endregion

    // ── Public API ──

    public void StartGame()
    {
        CurrentState = GameState.Playing;
        IsPaused = false;
        Distance = 0f;
        IsCheatUsed = false;
        NearMissCombo = 0;
        ShardsCollected = 0;
        boostTimer = 0f;
        boostSpeedAdd = 0f;
        invincibilityTimer = 0f;
        IsInvincible = false;
        FeverSpeedMultiplier = 1f;
        currentZoneName = "";

        var tier = DifficultyConfig.GetTier(0f);
        CurrentScrollSpeed = tier.scrollSpeed * scrollSpeedMultiplier;

        OnGameStart?.Invoke();
    }

    /// <summary>
    /// 플레이어 등장(Entrance) 중 여부 설정 (true인 동안에는 배경 및 스크롤 완전 정지)
    /// </summary>
    public void SetPlayerEntering(bool entering)
    {
        IsPlayerEntering = entering;
        if (entering)
        {
            CurrentScrollSpeed = 0f;
        }
        else
        {
            var tier = DifficultyConfig.GetTier(Distance);
            CurrentScrollSpeed = tier.scrollSpeed * scrollSpeedMultiplier;
        }
    }

    /// <summary>
    /// 이동 거리(Distance)를 0으로 리셋합니다. (플레이어 등장 연출 완료 시점 등에 호출)
    /// </summary>
    public void ResetDistance()
    {
        Distance = 0f;
        SetPlayerEntering(false);
    }

    /// <summary>
    /// 최고 기록(Best Distance)을 0으로 초기화합니다.
    /// </summary>
    public void ResetBestDistance()
    {
        BestDistance = 0f;
        PlayerPrefs.DeleteKey("VeerscapeBest");
        PlayerPrefs.Save();
        Debug.Log("[GameManager] Best Distance reset to 0m.");
    }

    /// <summary>
    /// 인게임 일시정지 / 재개. 플레이 중일 때만 일시정지할 수 있습니다.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (paused && CurrentState != GameState.Playing) return;
        if (IsPaused == paused) return;

        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        OnPauseChanged?.Invoke(paused);
    }

    public void EndGame()
    {
        if (CurrentState != GameState.Playing) return;
        CurrentState = GameState.GameOver;

        if (!IsCheatUsed && Distance > BestDistance)
        {
            BestDistance = Distance;
            PlayerPrefs.SetFloat("VeerscapeBest", BestDistance);
            PlayerPrefs.Save();
        }

        CurrentScrollSpeed = 0f;
        OnGameOver?.Invoke();
        TriggerHitStop(0.15f);
    }

    public void RetryGame()
    {
        // 모든 활성 장애물 제거
        for (int i = ActiveObstacles.Count - 1; i >= 0; i--)
        {
            if (ActiveObstacles[i] != null) Destroy(ActiveObstacles[i].gameObject);
        }
        ActiveObstacles.Clear();

        CurrentState = GameState.Title;
    }

    public void ApplyBoost(float additionalSpeed, float duration)
    {
        boostInitialAmount = additionalSpeed;
        boostDuration = duration;
        boostTimer = duration;
        boostSpeedAdd = additionalSpeed;
    }

    /// <summary>일정 시간 무적 (Fever 종료 직후 등)</summary>
    public void SetInvincible(float duration)
    {
        if (duration <= 0f) return;
        IsInvincible = true;
        invincibilityTimer = Mathf.Max(invincibilityTimer, duration);
    }

    /// <summary>
    /// Near Miss 판정 시 호출. 콤보 증가 (속도 부스트 없음 — Fever 게이지 채우는 용도).
    /// (프레임 드랍처럼 느껴지는 HitStop과 장애물 통과를 유발하는 무적 버그 제거)
    /// </summary>
    public void TriggerNearMiss()
    {
        NearMissCombo++;
        comboResetTimer = COMBO_RESET_TIME;

        // 충돌 무적 제거: Near Miss 발동 중이라도 킬존 충돌 시 정상 사망하도록 하여 장애물 통과 버그 해결
        IsInvincible = false;
        invincibilityTimer = 0f;

        OnNearMiss?.Invoke(NearMissCombo);
    }

    /// <summary>
    /// 노란색 샤드(코인) 획득 처리
    /// </summary>
    public void CollectShard(int amount = 1)
    {
        ShardsCollected += amount;
        Wallet.Add(amount);
        OnShardCollected?.Invoke(ShardsCollected);
    }

    public void TriggerHitStop(float duration)
    {
        StartCoroutine(HitStopRoutine(duration));
    }

    private System.Collections.IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0.01f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
    }
}
