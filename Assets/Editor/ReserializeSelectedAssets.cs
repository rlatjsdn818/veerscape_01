#if UNITY_EDITOR
using System.Linq;
using UnityEditor;

/// <summary>
/// Project 창에서 선택한 에셋을 현재 Unity 버전 형식으로 다시 저장합니다.
/// ("... below the supported minimum. Open and re-save the file to upgrade." 경고 해결용)
/// </summary>
public static class ReserializeSelectedAssets
{
    [MenuItem("Assets/Reserialize Selected", false, 2000)]
    private static void Reserialize()
    {
        var paths = Selection.assetGUIDs
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p))
            .ToArray();
        if (paths.Length == 0) return;

        AssetDatabase.ForceReserializeAssets(paths);
        UnityEngine.Debug.Log($"[Reserialize] {paths.Length} asset(s) re-saved:\n" + string.Join("\n", paths));
    }

    [MenuItem("Assets/Reserialize Selected", true)]
    private static bool Validate() => Selection.assetGUIDs.Length > 0;
}
#endif
