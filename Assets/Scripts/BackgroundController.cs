using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 배경의 세로 격자선 + 떠다니는 먼지 파티클.
/// - 격자선은 오브젝트 풀로 재사용 (매번 생성/파괴하지 않음)
/// - 파티클 버퍼는 한 번만 만들어 재사용 (매 프레임 메모리 할당 없음)
/// - 단계별 색은 ZoneVisualController 가 SetExternalZoneColor 로 넘겨줌
/// </summary>
public class BackgroundController : MonoBehaviour
{
    private Sprite whiteSprite;

    [Header("Bounds & Spacing")]
    public float spawnX = 12f;
    public float destroyX = -12f;
    public float topY = 4.2f;
    public float bottomY = -4.2f;
    public float lineSpacing = 3f;

    [Header("Colors")]
    [Tooltip("단계 색을 받기 전 기본 격자/파티클 색")]
    public Color defaultColor = new Color(0.039f, 0.188f, 0.188f, 1f);
    public float colorTransitionSpeed = 1f;
    [Tooltip("격자선 불투명도")]
    [Range(0f, 1f)] public float gridAlpha = 0.08f;
    [Tooltip("먼지 파티클 불투명도")]
    [Range(0f, 1f)] public float particleAlpha = 0.3f;

    private readonly List<SpriteRenderer> gridLines = new List<SpriteRenderer>();
    private readonly Stack<SpriteRenderer> linePool = new Stack<SpriteRenderer>();
    private float distanceSinceLastSpawn = 0f;

    private Color currentColor;
    private Color targetColor;

    private ParticleSystem ambientParticles;
    private ParticleSystem.Particle[] particleBuffer;

    private void Awake()
    {
        CreateProceduralAssets();
        CreateAmbientParticles();

        targetColor = defaultColor;
        currentColor = targetColor;
        UpdateColors();

        PrewarmLines();
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStart += HandleGameStart;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStart -= HandleGameStart;
        }
    }

    /// <summary>
    /// 단계 데이터(ZoneVisualProfile)에서 격자/파티클 색을 받음.
    /// </summary>
    public void SetExternalZoneColor(Color c)
    {
        targetColor = c;
    }

    private void HandleGameStart()
    {
        // 게임 시작 시 격자선 리셋 (풀로 반환 후 다시 배치)
        for (int i = gridLines.Count - 1; i >= 0; i--) ReleaseLine(gridLines[i]);
        gridLines.Clear();
        distanceSinceLastSpawn = 0f;

        currentColor = targetColor;
        UpdateColors();

        PrewarmLines();
    }

    private void PrewarmLines()
    {
        float startX = Camera.main != null ? Camera.main.transform.position.x - 15f : -15f;
        float endX = Camera.main != null ? Camera.main.transform.position.x + 20f : 20f;
        for (float x = startX; x <= endX; x += lineSpacing)
        {
            SpawnVerticalLineAt(x);
        }
    }

    private void CreateProceduralAssets()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
    }

    private SpriteRenderer GetLine()
    {
        if (linePool.Count > 0)
        {
            var pooled = linePool.Pop();
            pooled.gameObject.SetActive(true);
            return pooled;
        }

        GameObject lineObj = new GameObject("GridLine");
        lineObj.transform.SetParent(transform);
        lineObj.transform.localScale = new Vector3(0.02f, 10f, 1f);

        SpriteRenderer sr = lineObj.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite;
        sr.sortingOrder = -100;
        return sr;
    }

    private void ReleaseLine(SpriteRenderer sr)
    {
        if (sr == null) return;
        sr.gameObject.SetActive(false);
        linePool.Push(sr);
    }

    private void CreateAmbientParticles()
    {
        GameObject psObj = new GameObject("AmbientParticles");
        psObj.transform.SetParent(transform);
        psObj.transform.position = Vector3.zero;

        ambientParticles = psObj.AddComponent<ParticleSystem>();
        var main = ambientParticles.main;
        main.loop = true;
        main.startLifetime = 5f;
        main.startSpeed = 0f;
        main.startSize = 0.05f;
        main.maxParticles = 50;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ambientParticles.emission;
        emission.rateOverTime = 10f;

        var shape = ambientParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(25f, 10f, 1f);

        var renderer = ambientParticles.GetComponent<ParticleSystemRenderer>();
        renderer.material = new Material(Shader.Find("Sprites/Default"));

        particleBuffer = new ParticleSystem.Particle[main.maxParticles];

        ambientParticles.Play();
    }

    private void Update()
    {
        if (ambientParticles != null && Camera.main != null)
        {
            ambientParticles.transform.position = new Vector3(Camera.main.transform.position.x, 0, 0);
        }

        UpdateColorTransition();

        bool isPlaying = false;
        float currentSpeed = 0f;

        if (GameManager.Instance != null)
        {
            isPlaying = GameManager.Instance.CurrentState == GameManager.GameState.Playing && !GameManager.Instance.IsPlayerEntering;
            currentSpeed = GameManager.Instance.CurrentScrollSpeed;
        }

        if (isPlaying && currentSpeed > 0f)
        {
            RecycleLines();
            HandleSpawning(currentSpeed);
            UpdateParticles(currentSpeed);
        }
    }

    private void UpdateColorTransition()
    {
        if (currentColor != targetColor)
        {
            currentColor = Color.Lerp(currentColor, targetColor, Time.deltaTime * colorTransitionSpeed);
            UpdateColors();
        }
    }

    private void UpdateColors()
    {
        Color gridColor = currentColor;
        gridColor.a = gridAlpha;
        for (int i = 0; i < gridLines.Count; i++)
        {
            if (gridLines[i] != null) gridLines[i].color = gridColor;
        }

        if (ambientParticles != null)
        {
            var main = ambientParticles.main;
            Color pColor = currentColor;
            pColor.a = particleAlpha;
            main.startColor = pColor;
        }
    }

    private void RecycleLines()
    {
        float camX = Camera.main != null ? Camera.main.transform.position.x : 0f;
        for (int i = gridLines.Count - 1; i >= 0; i--)
        {
            var line = gridLines[i];
            if (line == null)
            {
                gridLines.RemoveAt(i);
                continue;
            }

            // 카메라보다 훨씬 뒤처지면 풀로 반환
            if (line.transform.position.x < camX - 15f)
            {
                ReleaseLine(line);
                gridLines.RemoveAt(i);
            }
        }
    }

    private void HandleSpawning(float speed)
    {
        distanceSinceLastSpawn += speed * Time.deltaTime;
        if (distanceSinceLastSpawn >= lineSpacing)
        {
            float camX = Camera.main != null ? Camera.main.transform.position.x : 0f;
            SpawnVerticalLineAt(camX + 20f);
            distanceSinceLastSpawn -= lineSpacing;
        }
    }

    private void SpawnVerticalLineAt(float xPos)
    {
        SpriteRenderer sr = GetLine();
        sr.transform.position = new Vector3(xPos, 0f, 0f);
        Color gridColor = currentColor;
        gridColor.a = gridAlpha;
        sr.color = gridColor;
        gridLines.Add(sr);
    }

    private void UpdateParticles(float speed)
    {
        if (ambientParticles == null) return;

        int numParticlesAlive = ambientParticles.GetParticles(particleBuffer);
        float camX = Camera.main != null ? Camera.main.transform.position.x : 0f;
        Vector3 drift = Vector3.right * (speed * 0.5f) * Time.deltaTime; // 패럴랙스

        for (int i = 0; i < numParticlesAlive; i++)
        {
            particleBuffer[i].position += drift;

            // 너무 뒤처지면 앞으로 감기
            if (particleBuffer[i].position.x < camX - 15f)
            {
                Vector3 pos = particleBuffer[i].position;
                pos.x += 35f;
                particleBuffer[i].position = pos;
            }
        }
        ambientParticles.SetParticles(particleBuffer, numParticlesAlive);
    }
}
