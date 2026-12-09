using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// DISTORTION 단계 배경: 앞 단계들의 배경(산, 도시, 언덕 등) 이미지에서
/// 무작위로 깨진 조각을 잘라내 화면 여기저기에 뒤죽박죽 띄웁니다.
/// 조각들은 화면 안쪽 먼 곳에서 생겨나 점점 커지며 앞(화면 밖)으로 날아오고, 가끔 툭툭 튀듯이 자리를 바꿉니다.
/// GameManagers 등에 붙이고, Source Sprites 에 조각을 떼어올 배경 스프라이트를 넣으면 됩니다.
/// </summary>
public class DistortionDebris : MonoBehaviour
{
    [Tooltip("이 단계들에서만 보임")]
    public string[] zones = { "DISTORTION" };
    [Tooltip("조각을 떼어올 배경 스프라이트들")]
    public Sprite[] sourceSprites;

    [Header("조각")]
    public int pieceCount = 18;
    [Tooltip("원본 이미지 가로 대비 조각 크기 비율 (최소, 최대)")]
    public Vector2 pieceSizeRatio = new Vector2(0.12f, 0.32f);
    [Tooltip("조각을 화면에 그릴 배율 (최소, 최대)")]
    public Vector2 pieceScale = new Vector2(0.6f, 1.4f);
    [Tooltip("원본 이미지에서 조각을 떼어올 세로 위치 범위 (0 = 맨 아래, 1 = 맨 위). 산/건물이 아래쪽에 몰려 있어서 아래쪽 위주")]
    public Vector2 sourceHeightRange = new Vector2(0.08f, 0.5f);
    [Tooltip("조각 밝기 (최소, 최대)")]
    public Vector2 brightness = new Vector2(0.18f, 0.45f);
    public int sortingOrder = -3;

    [Header("움직임 (뒤 → 앞)")]
    [Tooltip("조각이 생겨나는 깊이 (클수록 멀리서 작게 시작)")]
    public float farDepth = 8f;
    [Tooltip("이 깊이까지 오면 화면 밖으로 지나간 것으로 보고 다시 생성")]
    public float nearDepth = 0.35f;
    [Tooltip("앞으로 날아오는 속도 (깊이/초, 최소~최대)")]
    public Vector2 approachSpeed = new Vector2(2.5f, 5f);
    [Tooltip("조각이 퍼져나가는 범위 (화면 크기 배율)")]
    public float spread = 1.3f;
    public Vector2 spinSpeed = new Vector2(-70f, 70f);
    [Tooltip("조각이 툭 튀며 자리를 바꾸는 간격 (초)")]
    public Vector2 jumpInterval = new Vector2(0.15f, 0.6f);
    [Tooltip("툭 튈 때 이동 거리")]
    public float jumpDistance = 0.6f;

    [Header("등장/퇴장")]
    public float fadeTime = 0.1f; // 단계 전환 회색 화면에 가려진 동안 바로 바뀌도록 짧게

    private class Piece
    {
        public Transform t;
        public MeshRenderer mr;
        public float z, spin, speed, halfSize, scale;
        public Vector2 offset;
    }

    private readonly List<Piece> pieces = new List<Piece>();
    private readonly Dictionary<Texture, Material> mats = new Dictionary<Texture, Material>();
    private Camera cam;
    private Vector3 prevCam;
    private float visibility;
    private float jumpTimer;
    private MaterialPropertyBlock block;

    void Start()
    {
        cam = Camera.main;
        if (cam != null) prevCam = cam.transform.position;
        block = new MaterialPropertyBlock();
        jumpTimer = Random.Range(jumpInterval.x, jumpInterval.y);
    }

    void OnDestroy()
    {
        foreach (var m in mats.Values) if (m != null) Destroy(m);
    }

    void LateUpdate()
    {
        if (cam == null) { cam = Camera.main; if (cam == null) return; prevCam = cam.transform.position; }
        Vector3 camDelta = cam.transform.position - prevCam;
        prevCam = cam.transform.position;

        float target = InZone() ? 1f : 0f;
        visibility = Mathf.MoveTowards(visibility, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));

        if (visibility <= 0f)
        {
            if (pieces.Count > 0) ClearAll();
            return;
        }
        if (pieces.Count == 0) SpawnAll();

        float dt = Time.deltaTime;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;

        // 가끔 아무 조각이나 툭 튀게 (혼돈)
        jumpTimer -= dt;
        if (jumpTimer <= 0f && pieces.Count > 0)
        {
            jumpTimer = Random.Range(jumpInterval.x, jumpInterval.y);
            var j = pieces[Random.Range(0, pieces.Count)];
            j.offset += Random.insideUnitCircle * jumpDistance;
            j.t.Rotate(0f, 0f, Random.Range(-35f, 35f));
        }

        foreach (var p in pieces)
        {
            // 가까워질수록 빨라짐 (원근감)
            p.z -= p.speed * dt * Mathf.Lerp(1f, 2.5f, 1f - p.z / farDepth);
            if (p.z <= nearDepth)
            {
                Rebuild(p, 0f, 0f);
                p.z = farDepth;
            }
            Place(p, c);
            p.t.Rotate(0f, 0f, p.spin * dt);

            // 멀리서는 서서히 나타남
            float a = Mathf.Clamp01((farDepth - p.z) / (farDepth * 0.25f));
            p.mr.GetPropertyBlock(block);
            block.SetColor("_Color", new Color(1f, 1f, 1f, visibility * a));
            p.mr.SetPropertyBlock(block);
        }
    }

    private bool InZone()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.CurrentState == GameManager.GameState.Title || !DifficultyConfig.HasProfile) return false;
        string zone = DifficultyConfig.GetTier(gm.Distance).zoneName;
        foreach (var z in zones) if (z == zone) return true;
        return false;
    }

    private void SpawnAll()
    {
        if (sourceSprites == null || sourceSprites.Length == 0) return;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;
        for (int i = 0; i < pieceCount; i++)
        {
            var go = new GameObject("DebrisPiece");
            go.transform.SetParent(transform, true);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sortingOrder = sortingOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var p = new Piece { t = go.transform, mr = mr };
            pieces.Add(p);
            Rebuild(p, 0f, 0f);
            p.z = Mathf.Lerp(nearDepth, farDepth, (i + Random.value) / pieceCount); // 처음부터 여러 깊이에 흩어 둠
            Place(p, c);
        }
    }

    /// <summary>무작위 배경에서 무작위 다각형 조각을 새로 떼어와 그 자리에 놓음</summary>
    private void Rebuild(Piece p, float x, float y)
    {
        Sprite s = sourceSprites[Random.Range(0, sourceSprites.Length)];
        if (s == null) return;
        Rect r = s.textureRect;
        Texture tex = s.texture;

        // 원본 이미지 안에서 조각 중심과 크기
        float size = r.width * Random.Range(pieceSizeRatio.x, pieceSizeRatio.y);
        float cx = Random.Range(r.xMin + size * 0.5f, r.xMax - size * 0.5f);
        float cy = r.yMin + r.height * Random.Range(sourceHeightRange.x, sourceHeightRange.y);

        // 깨진 유리처럼 들쭉날쭉한 다각형 (3~6각)
        int n = Random.Range(3, 7);
        var angles = new float[n];
        for (int i = 0; i < n; i++) angles[i] = Random.value * Mathf.PI * 2f;
        System.Array.Sort(angles);
        var verts = new Vector3[n + 1];
        var uvs = new Vector2[n + 1];
        var cols = new Color[n + 1];
        float ppu = s.pixelsPerUnit;
        float scale = Random.Range(pieceScale.x, pieceScale.y);
        float b = Random.Range(brightness.x, brightness.y);
        Color col = new Color(b, b, b, 1f);
        verts[0] = Vector3.zero;
        uvs[0] = new Vector2(cx / tex.width, cy / tex.height);
        cols[0] = col;
        float maxR = 0f;
        for (int i = 0; i < n; i++)
        {
            float rad = size * 0.5f * Random.Range(0.45f, 1f);
            Vector2 off = new Vector2(Mathf.Cos(angles[i]), Mathf.Sin(angles[i])) * rad;
            float px = Mathf.Clamp(cx + off.x, r.xMin, r.xMax);
            float py = Mathf.Clamp(cy + off.y, r.yMin, r.yMax);
            verts[i + 1] = new Vector3((px - cx) / ppu, (py - cy) / ppu, 0f) * scale;
            uvs[i + 1] = new Vector2(px / tex.width, py / tex.height);
            cols[i + 1] = col;
            maxR = Mathf.Max(maxR, verts[i + 1].magnitude);
        }
        var tris = new int[n * 3];
        for (int i = 0; i < n; i++)
        {
            tris[i * 3] = 0;
            tris[i * 3 + 1] = 1 + (i + 1) % n;
            tris[i * 3 + 2] = 1 + i;
        }

        var mf = p.t.GetComponent<MeshFilter>();
        var mesh = mf.mesh;
        mesh.Clear();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();

        p.mr.sharedMaterial = GetMat(tex);
        p.halfSize = maxR;
        p.speed = Random.Range(approachSpeed.x, approachSpeed.y);
        p.spin = Random.Range(spinSpeed.x, spinSpeed.y);
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        p.offset = new Vector2(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH)) * spread;
        p.scale = Random.value < 0.5f ? -1f : 1f; // 좌우 뒤집기
        p.z = farDepth;
        p.t.rotation = Quaternion.Euler(0f, 0f, Random.Range(-60f, 60f) + (Random.value < 0.2f ? 180f : 0f));
        p.mr.sortingOrder = sortingOrder;
    }

    /// <summary>깊이(z)에 따라 화면 중심에서 바깥으로 퍼지며 커지게 배치</summary>
    private void Place(Piece p, Vector3 camPos)
    {
        float k = 1f / Mathf.Max(0.05f, p.z);
        // z 위치: 먼 조각이 먼저(뒤에) 그려지도록
        p.t.position = new Vector3(camPos.x + p.offset.x * k, camPos.y + p.offset.y * k, 5f + p.z);
        p.t.localScale = new Vector3(p.scale * k, k, 1f);
    }

    private Material GetMat(Texture tex)
    {
        if (!mats.TryGetValue(tex, out var m) || m == null)
        {
            m = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            mats[tex] = m;
        }
        return m;
    }

    private void ClearAll()
    {
        foreach (var p in pieces) if (p.t != null) Destroy(p.t.gameObject);
        pieces.Clear();
    }
}
