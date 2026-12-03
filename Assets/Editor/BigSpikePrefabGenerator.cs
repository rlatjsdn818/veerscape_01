#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// 바닥/천장 큰 가시 프리팹 생성기: "가느다란 기둥 + 꼭대기 가시머리" 구조.
/// 실제 배치(높이에 따른 머리/기둥/받침 크기)와 히트박스는 BigSpikeLayout 이 런타임에 계산합니다.
/// </summary>
public static class BigSpikePrefabGenerator
{
    private const string PrefabPath = "Assets/Prefabs/BigSpikePrefab.prefab";
    private const string HeadSpritePath = "Assets/Sprites/bigspike_head.png";
    private const string PoleSpritePath = "Assets/Sprites/bigspike_pole.png";
    private const string BaseSpritePath = "Assets/Sprites/bigspike_base.png";

    [MenuItem("Veerscape/Generate Big Spike Prefab", false, 1)]
    public static void GeneratePrefab()
    {
        // 1. Root
        GameObject root = new GameObject("BigSpikePrefab");

        Obstacle obstacle = root.AddComponent<Obstacle>();
        obstacle.rotateSpeed = 0f;
        obstacle.isMoving = false;

        // Near Miss 트리거 (모양은 BigSpikeLayout 이 생성)
        PolygonCollider2D nearMissCol = root.AddComponent<PolygonCollider2D>();
        nearMissCol.isTrigger = true;

        BigSpikeLayout layout = root.AddComponent<BigSpikeLayout>();

        // 2. Visual (Head → Pole → Base 순서: 스포너의 GetComponentInChildren 이 Head 를 먼저 찾음)
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        Material spriteMat = FindExistingSpriteMaterial();
        layout.head = CreatePart(visual.transform, "Head", LoadSprite(HeadSpritePath), spriteMat);
        layout.pole = CreatePart(visual.transform, "Pole", LoadSprite(PoleSpritePath), spriteMat);
        layout.baseplate = CreatePart(visual.transform, "Base", LoadSprite(BaseSpritePath), spriteMat);

        // 3. KillZone
        GameObject killZone = new GameObject("KillZone");
        killZone.transform.SetParent(root.transform, false);
        killZone.AddComponent<ObstacleKillZone>();
        PolygonCollider2D killCol = killZone.AddComponent<PolygonCollider2D>();
        killCol.isTrigger = true;

        layout.killCollider = killCol;
        layout.nearMissCollider = nearMissCol;

        // 프리팹 미리보기용 기본 배치 (높이 1)
        layout.Layout(1f);

        // 4. 저장
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[BigSpikePrefabGenerator] '{PrefabPath}' 생성 완료!");
    }

    private static SpriteRenderer CreatePart(Transform parent, string name, Sprite sprite, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = Color.white;
        if (mat != null) sr.sharedMaterial = mat;
        if (sprite == null) Debug.LogWarning($"[BigSpikePrefabGenerator] 스프라이트를 찾을 수 없음: {name}");
        return sr;
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s != null) return s;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sub) return sub;
        }
        return null;
    }

    /// <summary>기존 장애물 프리팹이 쓰는 스프라이트 머티리얼을 그대로 사용 (렌더링 일관성)</summary>
    private static Material FindExistingSpriteMaterial()
    {
        var obstacle = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ObstaclePrefab.prefab");
        if (obstacle != null)
        {
            var sr = obstacle.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) return sr.sharedMaterial;
        }
        return null;
    }
}
#endif
