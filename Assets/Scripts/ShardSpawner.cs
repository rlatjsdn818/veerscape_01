using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 노란색 샤드(코인)를 공중 이곳저곳에 하나씩 무작위로 배치하는 스포너.
/// (장애물과 겹친 샤드는 Shard 가 화면에 들어오기 전에 스스로 제거)
/// </summary>
public class ShardSpawner : MonoBehaviour
{
    [Header("Prefab Reference")]
    [Tooltip("생성할 샤드(코인) 프리팹")]
    [SerializeField] private GameObject shardPrefab;

    [Header("Spawn Settings")]
    [Tooltip("샤드 생성 간격 (초)")]
    public float minSpawnInterval = 0.6f;
    public float maxSpawnInterval = 1.4f;

    [Tooltip("샤드 생성 확률 (0.0 ~ 1.0)")]
    [Range(0f, 1f)]
    public float spawnChance = 0.85f;

    [Header("Area")]
    [Tooltip("샤드가 놓일 높이 범위")]
    public float minY = -3.4f;
    public float maxY = 3.4f;
    [Tooltip("화면 오른쪽 밖 생성 위치 (카메라 기준 X)")]
    public float spawnAheadX = 22f;
    [Tooltip("생성 X 위치 무작위 흔들림")]
    public float spawnJitterX = 2f;

    private float spawnTimer;
    private GameManager gm;
    private readonly List<GameObject> activeShards = new List<GameObject>();

    void Start()
    {
        gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStart += ResetShards;
            gm.OnGameOver += ResetShards;
        }

        spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnGameStart -= ResetShards;
            gm.OnGameOver -= ResetShards;
        }
    }

    void Update()
    {
        if (gm == null || gm.CurrentState != GameManager.GameState.Playing || gm.IsPlayerEntering) return;

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            if (Random.value <= spawnChance && shardPrefab != null)
            {
                SpawnSingle();
            }
            spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        }
    }

    /// <summary>무작위 높이에 샤드 하나</summary>
    void SpawnSingle()
    {
        float camX = Camera.main != null ? Camera.main.transform.position.x : 0f;
        float x = camX + spawnAheadX + Random.Range(0f, spawnJitterX);
        float y = Random.Range(minY, maxY);
        GameObject shard = Instantiate(shardPrefab, new Vector3(x, y, 0f), Quaternion.identity);
        activeShards.RemoveAll(s => s == null); // 먹었거나 지나간 샤드 정리
        activeShards.Add(shard);
    }

    public void ResetShards()
    {
        for (int i = activeShards.Count - 1; i >= 0; i--)
        {
            if (activeShards[i] != null) Destroy(activeShards[i]);
        }
        activeShards.Clear();
        spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
    }
}
