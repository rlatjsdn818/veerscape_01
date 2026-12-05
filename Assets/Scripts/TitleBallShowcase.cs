using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 메인(타이틀) 화면 배경에서 랜덤한 커스터마이즈 조합(공 스킨 + 트레일 + 테두리)의 공들이
/// 게임처럼 위아래로 지그재그 튕기며 화면을 가로질러 뛰어다니게 합니다.
/// 게임을 시작하면 모두 사라집니다. GameManagers 등 씬 오브젝트에 붙이세요.
/// </summary>
public class TitleBallShowcase : MonoBehaviour
{
    [Header("Count")]
    [Tooltip("화면에 동시에 보이는 최소 공 개수")]
    [Min(0)] public int minBalls = 3;
    [Tooltip("화면에 동시에 보이는 최대 공 개수")]
    [Min(1)] public int maxBalls = 5;
    [Tooltip("다음 공이 나오기까지의 간격(초) 범위")]
    public Vector2 spawnDelay = new Vector2(0.4f, 1.4f);

    [Header("Motion")]
    [Tooltip("가로 이동 속도 범위")]
    public Vector2 horizontalSpeed = new Vector2(3.5f, 6.5f);
    [Tooltip("세로(지그재그) 속도 범위")]
    public Vector2 verticalSpeed = new Vector2(3f, 5f);
    [Tooltip("튕기는 위/아래 경계 (바닥/천장 안쪽)")]
    public float verticalBound = 3.6f;

    private class Ball
    {
        public Transform t;
        public float vx, vy, radius;
    }

    private readonly List<Ball> balls = new List<Ball>();
    private GameManager gm;
    private Camera cam;
    private Vector3 lastCamPos;
    private float spawnTimer;
    private int targetCount;

    // 플레이어에서 복사해 오는 기준값
    private TrailRenderer playerTrail;
    private Shader outlineShader;
    private float ballDiameter = 0.85f;
    private int sortingLayerID, sortingOrder = 5;
    private bool sourceReady;

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null) gm.OnGameStart += ClearAll;
        PickTargetCount();
    }

    void OnDestroy()
    {
        if (gm != null) gm.OnGameStart -= ClearAll;
    }

    private void PickTargetCount() => targetCount = Random.Range(Mathf.Min(minBalls, maxBalls), Mathf.Max(minBalls, maxBalls) + 1);

    private bool PrepareSource()
    {
        if (sourceReady) return true;
        var player = FindAnyObjectByType<PlayerController>();
        if (player == null) return false;
        playerTrail = player.GetComponent<TrailRenderer>();
        var outline = player.GetComponent<PlayerOutline>();
        if (outline != null) outlineShader = outline.solidColorShader;
        var sr = player.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            ballDiameter = sr.sprite.bounds.size.x * Mathf.Abs(player.transform.lossyScale.x);
            sortingLayerID = sr.sortingLayerID;
            sortingOrder = Mathf.Max(5, sr.sortingOrder);
        }
        sourceReady = true;
        return true;
    }

    void Update()
    {
        if (cam == null) { cam = Camera.main; if (cam != null) lastCamPos = cam.transform.position; }
        if (cam == null) return;

        bool title = gm == null || gm.CurrentState == GameManager.GameState.Title;
        if (!title)
        {
            if (balls.Count > 0) ClearAll();
            return;
        }

        // 카메라가 움직여도 공들은 화면 기준으로 움직이도록 카메라 이동량만큼 같이 옮김
        Vector3 camDelta = cam.transform.position - lastCamPos;
        lastCamPos = cam.transform.position;

        float dt = Time.deltaTime;
        float halfW = cam.orthographicSize * cam.aspect;
        float camX = cam.transform.position.x, camY = cam.transform.position.y;

        for (int i = balls.Count - 1; i >= 0; i--)
        {
            var b = balls[i];
            if (b.t == null) { balls.RemoveAt(i); continue; }
            Vector3 p = b.t.position + new Vector3(camDelta.x, camDelta.y, 0f);
            p.x += b.vx * dt;
            p.y += b.vy * dt;

            // 게임처럼 위/아래 경계에 닿으면 반대로 튕김 (지그재그)
            float top = camY + verticalBound - b.radius, bottom = camY - verticalBound + b.radius;
            if (p.y > top) { p.y = top; b.vy = -Mathf.Abs(b.vy); }
            else if (p.y < bottom) { p.y = bottom; b.vy = Mathf.Abs(b.vy); }
            b.t.position = p;

            // 반대편 화면 밖으로 나가면 제거
            if ((b.vx > 0f && p.x > camX + halfW + 3f) || (b.vx < 0f && p.x < camX - halfW - 3f))
            {
                Destroy(b.t.gameObject);
                balls.RemoveAt(i);
                PickTargetCount();
            }
        }

        spawnTimer -= dt;
        if (spawnTimer <= 0f && balls.Count < targetCount)
        {
            spawnTimer = Random.Range(spawnDelay.x, spawnDelay.y);
            Spawn(camX, camY, halfW);
        }
    }

    private void Spawn(float camX, float camY, float halfW)
    {
        if (!PrepareSource()) return;
        var db = PlayerSkinManager.Instance != null ? PlayerSkinManager.Instance.database : null;

        // 랜덤 조합
        Sprite sprite = null;
        if (db != null)
        {
            int n = db.skins.Count + 1;
            int pick = Random.Range(0, n);
            sprite = pick == 0 ? db.defaultSprite : db.skins[pick - 1]?.sprite;
            if (sprite == null) sprite = db.defaultSprite;
        }
        if (sprite == null) return;
        string trailId = TrailStyles.All[Random.Range(0, TrailStyles.All.Length)].id;
        string outlineId = PlayerOutlines.All[Random.Range(0, PlayerOutlines.All.Length)].id;

        var go = new GameObject("TitleBall");
        go.layer = gameObject.layer;
        float dir = Random.value < 0.5f ? 1f : -1f;
        float y = camY + Random.Range(-verticalBound * 0.7f, verticalBound * 0.7f);
        go.transform.position = new Vector3(camX - dir * (halfW + 1.5f), y, 0f);
        float scale = ballDiameter / Mathf.Max(0.01f, sprite.bounds.size.x);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = dir < 0f; // 오른쪽 → 왼쪽으로 가는 공은 반대 방향을 바라봄 (테두리도 따라 뒤집힘)
        sr.sortingLayerID = sortingLayerID;
        sr.sortingOrder = sortingOrder;

        // 트레일: 플레이어 트레일 설정을 복사한 뒤 스타일 고정
        var tr = go.AddComponent<TrailRenderer>();
        if (playerTrail != null)
        {
            tr.time = playerTrail.time;
            tr.widthCurve = playerTrail.widthCurve;
            tr.widthMultiplier = playerTrail.widthMultiplier;
            tr.colorGradient = playerTrail.colorGradient;
            tr.sharedMaterials = playerTrail.sharedMaterials;
            tr.minVertexDistance = playerTrail.minVertexDistance;
            tr.numCapVertices = playerTrail.numCapVertices;
            tr.numCornerVertices = playerTrail.numCornerVertices;
            tr.textureMode = playerTrail.textureMode;
            tr.alignment = playerTrail.alignment;
        }
        tr.sortingLayerID = sortingLayerID;
        tr.Clear();
        var tc = go.AddComponent<TrailController>();
        tc.fixedStyle = trailId;

        // 테두리
        var ol = go.AddComponent<PlayerOutline>();
        ol.body = sr;
        ol.solidColorShader = outlineShader;
        ol.fixedOutlineId = outlineId;

        balls.Add(new Ball
        {
            t = go.transform,
            vx = dir * Random.Range(horizontalSpeed.x, horizontalSpeed.y),
            vy = (Random.value < 0.5f ? 1f : -1f) * Random.Range(verticalSpeed.x, verticalSpeed.y),
            radius = ballDiameter * 0.5f
        });
    }

    private void ClearAll()
    {
        foreach (var b in balls) if (b.t != null) Destroy(b.t.gameObject);
        balls.Clear();
        spawnTimer = 0f;
    }
}
