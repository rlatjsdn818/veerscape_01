using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// PlayerSkinDatabase 인스펙터에 "폴더에서 다시 수집" 버튼 추가 +
/// 지정 폴더의 스프라이트가 추가/삭제/이동되면 자동 갱신.
/// (씬/프리팹을 조립하지 않고 데이터 에셋의 목록만 채웁니다)
/// </summary>
[CustomEditor(typeof(PlayerSkinDatabase))]
public class PlayerSkinDatabaseEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var db = (PlayerSkinDatabase)target;
        serializedObject.Update();

        // 폴더 선택 필드 (경로 문자열로 저장)
        var folderAsset = string.IsNullOrEmpty(db.skinFolderPath) ? null
            : AssetDatabase.LoadAssetAtPath<DefaultAsset>(db.skinFolderPath);
        var picked = (DefaultAsset)EditorGUILayout.ObjectField("Skin Folder", folderAsset, typeof(DefaultAsset), false);
        if (picked != folderAsset)
        {
            string path = picked != null ? AssetDatabase.GetAssetPath(picked) : "";
            if (path == "" || AssetDatabase.IsValidFolder(path))
            {
                Undo.RecordObject(db, "Set Skin Folder");
                db.skinFolderPath = path;
                EditorUtility.SetDirty(db);
                if (path != "") PlayerSkinDatabaseCollector.Collect(db);
            }
        }

        DrawPropertiesExcluding(serializedObject, "m_Script", "skinFolderPath");
        serializedObject.ApplyModifiedProperties();

        EditorGUILayout.Space();
        bool hasFolder = PlayerSkinDatabaseCollector.GetFolderPath(db) != null;
        using (new EditorGUI.DisabledScope(!hasFolder))
        {
            if (GUILayout.Button("Refresh From Folder", GUILayout.Height(28)))
            {
                PlayerSkinDatabaseCollector.Collect(db);
            }
        }
        if (!hasFolder)
        {
            EditorGUILayout.HelpBox("Skin Folder 에 커스터마이즈 스프라이트 폴더(예: Assets/Sprites/1x)를 지정하세요.", MessageType.Info);
        }
        EditorGUILayout.LabelField($"Skins: {db.skins.Count}");
    }
}

public static class PlayerSkinDatabaseCollector
{
    public static string GetFolderPath(PlayerSkinDatabase db)
    {
        string path = db.skinFolderPath;
        return (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path)) ? path.TrimEnd('/') : null;
    }

    /// <summary>폴더 안 스프라이트를 이름순으로 수집. 기존 항목의 id 는 유지.</summary>
    public static void Collect(PlayerSkinDatabase db)
    {
        string folder = GetFolderPath(db);
        if (folder == null) return;

        // 스프라이트 → 표시 이름 (텍스처 하나에 스프라이트가 하나면 파일 이름 사용: "공2_0" 대신 "공2")
        var sprites = new List<Sprite>();
        var names = new Dictionary<Sprite, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var inFile = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .Where(s => s != db.defaultSprite).ToList();
            foreach (var s in inFile)
            {
                if (names.ContainsKey(s)) continue;
                sprites.Add(s);
                names[s] = inFile.Count == 1 ? System.IO.Path.GetFileNameWithoutExtension(path) : s.name;
            }
        }
        var cmp = new NaturalComparer();
        sprites = sprites.OrderBy(s => AssetDatabase.GetAssetPath(s), cmp)
                         .ThenBy(s => s.name, cmp).ToList();

        var old = db.skins.Where(e => e != null && e.sprite != null)
                          .GroupBy(e => e.sprite).ToDictionary(g => g.Key, g => g.First());

        var result = new List<PlayerSkinDatabase.SkinEntry>();
        var usedIds = new HashSet<string> { PlayerSkinDatabase.DefaultSkinId };
        foreach (var s in sprites)
        {
            if (old.TryGetValue(s, out var existing) && !string.IsNullOrEmpty(existing.id) && usedIds.Add(existing.id))
            {
                result.Add(existing);
                continue;
            }
            string baseId = names[s];
            string id = baseId;
            int n = 2;
            while (!usedIds.Add(id)) id = baseId + "_" + n++;
            result.Add(new PlayerSkinDatabase.SkinEntry { id = id, sprite = s });
        }

        bool changed = result.Count != db.skins.Count || result.Where((e, i) => db.skins[i] != e).Any();
        if (!changed) return;

        Undo.RecordObject(db, "Refresh Player Skins");
        db.skins = result;
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
    }

    /// <summary>"공2" &lt; "공10" 순서가 되도록 숫자 인식 정렬</summary>
    private class NaturalComparer : IComparer<string>
    {
        public int Compare(string a, string b) => EditorUtility.NaturalCompare(a, b);
    }
}

/// <summary>스킨 폴더 안의 에셋이 바뀌면 autoRefresh 가 켜진 데이터베이스를 자동 갱신</summary>
public class PlayerSkinFolderWatcher : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        var changed = imported.Concat(deleted).Concat(moved).Concat(movedFrom).ToArray();
        if (changed.Length == 0) return;

        foreach (string guid in AssetDatabase.FindAssets("t:PlayerSkinDatabase"))
        {
            var db = AssetDatabase.LoadAssetAtPath<PlayerSkinDatabase>(AssetDatabase.GUIDToAssetPath(guid));
            if (db == null || !db.autoRefresh) continue;
            string folder = PlayerSkinDatabaseCollector.GetFolderPath(db);
            if (folder == null) continue;

            string prefix = folder.TrimEnd('/') + "/";
            if (changed.Any(p => p.StartsWith(prefix)))
            {
                EditorApplication.delayCall += () => { if (db != null) PlayerSkinDatabaseCollector.Collect(db); };
            }
        }
    }
}
