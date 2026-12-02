using UnityEngine;

/// <summary>
/// 플레이어 오브젝트에 붙여서 선택된 스킨 스프라이트를 SpriteRenderer 에 적용합니다.
/// targetRenderer 미할당 시 같은 오브젝트의 SpriteRenderer 를 사용합니다.
/// </summary>
public class PlayerSkinApplier : MonoBehaviour
{
    [Tooltip("스킨을 적용할 플레이어 SpriteRenderer")]
    public SpriteRenderer targetRenderer;

    private Sprite originalSprite;
    private PlayerSkinManager subscribed;

    void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
        if (targetRenderer != null) originalSprite = targetRenderer.sprite;
    }

    void Start()
    {
        subscribed = PlayerSkinManager.Instance;
        if (subscribed != null) subscribed.OnSkinChanged += HandleSkinChanged;
        Apply();
    }

    void OnDestroy()
    {
        if (subscribed != null) subscribed.OnSkinChanged -= HandleSkinChanged;
    }

    private void HandleSkinChanged(string id) => Apply();

    public void Apply()
    {
        if (targetRenderer == null) return;
        var mgr = PlayerSkinManager.Instance;
        Sprite s = mgr != null ? mgr.CurrentSprite : null;
        targetRenderer.sprite = s != null ? s : originalSprite;
    }
}
