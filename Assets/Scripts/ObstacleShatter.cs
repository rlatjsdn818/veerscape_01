using UnityEngine;

/// <summary>
/// 장애물을 조각내서 흩어지게 하는 연출. 장애물의 스프라이트를 격자로 잘라 파편으로 날립니다.
/// </summary>
public class ObstacleShatter : MonoBehaviour
{
    private Vector2 velocity;
    private float angularVelocity;
    private float lifetime;
    private float age;
    private float gravity;
    private SpriteRenderer sr;
    private Color baseColor;
    private Vector3 baseScale;
    private Sprite ownedSprite;

    /// <summary>root 아래 보이는 스프라이트들을 grid x grid 조각으로 깨뜨림 (root 는 호출 측에서 제거)</summary>
    public static void Shatter(GameObject root, Vector2 impactPoint, int grid, float speed, float lifetime, float scrollSpeed)
    {
        if (root == null) return;
        grid = Mathf.Max(1, grid);

        foreach (var src in root.GetComponentsInChildren<SpriteRenderer>())
        {
            if (src == null || !src.enabled || src.sprite == null || src.color.a <= 0.01f) continue;
            string n = src.gameObject.name;
            if (n == ObstacleSilhouette.OutlineName || n == FeverObstacleGlow.GlowName) continue; // 테두리 복사본(단계/Fever)은 제외
            ShatterRenderer(src, impactPoint, grid, speed, lifetime, scrollSpeed);
        }
    }

    /// <summary>SpriteRenderer 하나를 grid x grid 조각으로 깨뜨림 (원본은 호출 측에서 숨기거나 제거)</summary>
    public static void ShatterRenderer(SpriteRenderer src, Vector2 impactPoint, int grid, float speed, float lifetime, float scrollSpeed)
    {
        if (src == null || src.sprite == null) return;
        grid = Mathf.Max(1, grid);
        {
            var sprite = src.sprite;
            var t = src.transform;

            // 아틀라스에 꽉 채워 패킹된 스프라이트는 자를 수 없으므로 축소 복사본으로 대체
            // 9-slice/타일 모드(크기를 size 로 늘린 스프라이트)도 자르지 않고 복사본으로 대체
            bool simple = src.drawMode == SpriteDrawMode.Simple;
            bool canSlice = simple && (!sprite.packed || sprite.packingMode == SpritePackingMode.Rectangle);
            Rect texRect = canSlice ? sprite.textureRect : default;
            float ppu = sprite.pixelsPerUnit;

            for (int gx = 0; gx < grid; gx++)
            {
                for (int gy = 0; gy < grid; gy++)
                {
                    Sprite piece;
                    Vector3 worldPos;
                    Vector3 scale = t.lossyScale;

                    if (canSlice)
                    {
                        float w = texRect.width / grid;
                        float h = texRect.height / grid;
                        var sub = new Rect(texRect.x + gx * w, texRect.y + gy * h, w, h);
                        piece = Sprite.Create(sprite.texture, sub, new Vector2(0.5f, 0.5f), ppu);
                        piece.hideFlags = HideFlags.DontSave;

                        // 조각 중심의 원래 위치 (스프라이트 로컬 → 월드)
                        Vector2 cellCenterPx = new Vector2((gx + 0.5f) * w, (gy + 0.5f) * h);
                        Vector2 local = (cellCenterPx - sprite.pivot) / ppu;
                        if (src.flipX) local.x = -local.x;
                        if (src.flipY) local.y = -local.y;
                        worldPos = t.TransformPoint(local);
                    }
                    else
                    {
                        piece = sprite;
                        Bounds b = src.bounds;
                        worldPos = new Vector3(
                            Mathf.Lerp(b.min.x, b.max.x, (gx + 0.5f) / grid),
                            Mathf.Lerp(b.min.y, b.max.y, (gy + 0.5f) / grid), t.position.z);
                        if (simple) scale /= grid;
                    }

                    var go = new GameObject("ShatterPiece");
                    go.transform.SetPositionAndRotation(worldPos, t.rotation);
                    go.transform.localScale = scale;

                    var r = go.AddComponent<SpriteRenderer>();
                    r.sprite = piece;
                    r.color = src.color;
                    r.flipX = src.flipX;
                    r.flipY = src.flipY;
                    r.sortingLayerID = src.sortingLayerID;
                    r.sortingOrder = src.sortingOrder;
                    r.sharedMaterial = src.sharedMaterial;
                    if (!canSlice && !simple)
                    {
                        r.drawMode = src.drawMode;
                        r.size = src.size / grid;
                    }

                    var s = go.AddComponent<ObstacleShatter>();
                    Vector2 away = ((Vector2)worldPos - impactPoint);
                    if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle;
                    away.Normalize();
                    s.velocity = (away + Random.insideUnitCircle * 0.6f) * speed * Random.Range(0.6f, 1.2f);
                    s.velocity.x -= scrollSpeed; // 화면 스크롤과 함께 흘러가도록
                    s.angularVelocity = Random.Range(-720f, 720f);
                    s.lifetime = lifetime * Random.Range(0.75f, 1.15f);
                    s.gravity = 14f;
                    s.sr = r;
                    s.baseColor = r.color;
                    s.baseScale = scale;
                    s.ownedSprite = canSlice ? piece : null;
                }
            }
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / Mathf.Max(0.01f, lifetime));

        velocity.y -= gravity * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        transform.Rotate(0f, 0f, angularVelocity * Time.deltaTime);
        transform.localScale = baseScale * Mathf.Lerp(1f, 0.6f, k);

        var c = baseColor;
        c.a *= 1f - k * k;
        sr.color = c;

        if (age >= lifetime) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (ownedSprite != null) Destroy(ownedSprite);
    }
}
