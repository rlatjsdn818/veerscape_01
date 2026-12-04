using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 플레이어에 부착. 플레이어 주변 원(공 히트박스 + nearMissExtraRadius)으로
/// 장애물 Near Miss 영역(Obstacle 루트의 트리거)에 들어갔다 나오는 것을 추적하여
/// 사망 없이 빠져나오면 Near Miss 발동.
/// 죽는 판정(킬존)은 공 원래 히트박스 그대로이고, Near Miss 판정만 넓어집니다.
/// </summary>
public class NearMissSystem : MonoBehaviour
{
    [Tooltip("Near Miss 판정을 플레이어 히트박스보다 이만큼(월드 유닛, 반지름) 더 넓게")]
    [Min(0f)] public float nearMissExtraRadius = 0.3f;

    private GameManager gm;
    private CircleCollider2D body;
    private readonly HashSet<Obstacle> tracking = new HashSet<Obstacle>();
    private readonly HashSet<Obstacle> inside = new HashSet<Obstacle>();
    private readonly List<Obstacle> exited = new List<Obstacle>();
    private readonly List<Collider2D> hits = new List<Collider2D>();
    private ContactFilter2D filter;

    void Start()
    {
        gm = GameManager.Instance;
        body = GetComponent<CircleCollider2D>();
        filter = new ContactFilter2D { useTriggers = true };
        filter.NoFilter();
        filter.useTriggers = true;

        if (gm != null)
        {
            gm.OnGameStart += OnGameStart;
            gm.OnGameOver += OnGameOver;
        }
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= OnGameStart;
            gm.OnGameOver -= OnGameOver;
        }
    }

    void OnGameStart() => tracking.Clear();
    void OnGameOver() => tracking.Clear();

    /// <summary>현재 Near Miss 판정 반지름 (월드)</summary>
    public float DetectRadius
    {
        get
        {
            float r = 0.5f;
            if (body != null)
            {
                var s = body.transform.lossyScale;
                r = body.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
            }
            return r + nearMissExtraRadius;
        }
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing) return;

        Vector2 center = body != null ? (Vector2)body.bounds.center : (Vector2)transform.position;

        // 1) 지금 겹쳐 있는 장애물 Near Miss 영역 수집
        inside.Clear();
        hits.Clear();
        Physics2D.OverlapCircle(center, DetectRadius, filter, hits);
        foreach (var c in hits)
        {
            if (c == null) continue;
            var obstacle = c.GetComponent<Obstacle>();
            if (obstacle == null) continue;
            inside.Add(obstacle);
            if (!obstacle.hasTriggeredNearMiss) tracking.Add(obstacle);
        }

        // 2) 추적 중인데 더 이상 겹치지 않는 것 = 사망 없이 빠져나옴
        exited.Clear();
        foreach (var o in tracking)
            if (o == null || !inside.Contains(o)) exited.Add(o);

        foreach (var obstacle in exited)
        {
            tracking.Remove(obstacle);
            if (obstacle == null) continue; // 부서졌거나 제거된 장애물은 무시
            HandleExit(obstacle);
        }
    }

    void HandleExit(Obstacle obstacle)
    {
        // Fever 중 / 직후 무적 동안은 Near Miss 없음
        var fever = FeverSystem.Instance;
        if (fever != null && fever.BlocksNearMiss)
        {
            obstacle.hasTriggeredNearMiss = true;
            return;
        }

        if (!obstacle.hasTriggeredNearMiss)
        {
            obstacle.hasTriggeredNearMiss = true;
            gm.TriggerNearMiss();

            // Near Miss VFX 발동
            if (VFXManager.Instance != null)
                VFXManager.Instance.SpawnNearMissEffect(transform.position);
        }
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (body == null) body = GetComponent<CircleCollider2D>();
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        Vector3 c = body != null ? body.bounds.center : transform.position;
        Gizmos.DrawWireSphere(c, DetectRadius);
    }
#endif
}
