using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "정말 ~ 하겠습니까?" 확인 창. 씬의 확인 창 패널(ConfirmDialog)에 붙여 둡니다.
/// 사용: ConfirmDialog.Show("메시지", () => { OK 눌렀을 때 할 일 });
/// </summary>
public class ConfirmDialog : MonoBehaviour
{
    [Tooltip("메시지 텍스트")]
    public TMP_Text messageText;
    [Tooltip("확인 버튼")]
    public Button okButton;
    [Tooltip("취소 버튼")]
    public Button cancelButton;

    private Action onOk;
    private bool wired;

    private static ConfirmDialog instance;

    private static ConfirmDialog Find()
    {
        if (instance == null) instance = FindAnyObjectByType<ConfirmDialog>(FindObjectsInactive.Include);
        return instance;
    }

    /// <summary>확인 창을 띄움. OK 를 누르면 onConfirm 실행. 창이 씬에 없으면 바로 실행하지 않고 경고만 남김.</summary>
    public static void Show(string message, Action onConfirm)
    {
        var d = Find();
        if (d == null)
        {
            Debug.LogWarning("[ConfirmDialog] 씬에 확인 창이 없습니다.");
            return;
        }
        d.Open(message, onConfirm);
    }

    public static bool IsOpen => instance != null && instance.gameObject.activeInHierarchy;

    private void Open(string message, Action onConfirm)
    {
        if (!wired)
        {
            if (okButton != null) okButton.onClick.AddListener(OnOk);
            if (cancelButton != null) cancelButton.onClick.AddListener(Close);
            wired = true;
        }
        onOk = onConfirm;
        if (messageText != null) messageText.text = message;
        transform.SetAsLastSibling(); // 모든 패널 위에
        gameObject.SetActive(true);
    }

    private void OnOk()
    {
        var action = onOk;
        Close();
        action?.Invoke();
    }

    public void Close()
    {
        onOk = null;
        gameObject.SetActive(false);
    }

    void Update()
    {
        // Esc = 취소
        if (UIManager.EscapePressedThisFrame()) Close();
    }
}
