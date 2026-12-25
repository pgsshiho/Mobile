using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/// <summary>
/// 기존 SkillData의 description을 로컬라이제이션 테이블 항목으로 옮깁니다.
/// 메뉴 실행은 반복해도 기존 번역문을 덮어쓰지 않습니다.
/// </summary>
[InitializeOnLoad]
public static class SkillDescriptionLocalizationGenerator
{
    private const string TableName = "En";
    private const string SkillsRoot = "Assets/ScriptableObjects/Skills";
    private const string AutoGenerationSessionKey =
        "SkillDescriptionLocalizationGenerator.Generated";

    static SkillDescriptionLocalizationGenerator()
    {
        if (SessionState.GetBool(AutoGenerationSessionKey, false))
            return;

        EditorApplication.delayCall += GenerateOnEditorReady;
    }

    private static void GenerateOnEditorReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += GenerateOnEditorReady;
            return;
        }

        Generate();
        SessionState.SetBool(AutoGenerationSessionKey, true);
    }

    [MenuItem("Tools/Localization/Generate Skill Description Entries")]
    public static void Generate()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(TableName);

        if (collection == null)
        {
            Debug.LogError($"[Localization] String Table Collection '{TableName}'을 찾을 수 없습니다.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:SkillData", new[] { SkillsRoot });
        int generatedKeys = 0;
        int addedEntries = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(path);

            if (skill == null)
                continue;

            RegisterText(collection, skill, guid, skill.skillName,
                ref skill.skillNameLocalizationKey, "name",
                ref generatedKeys, ref addedEntries);

            RegisterText(collection, skill, guid, skill.description,
                ref skill.descriptionLocalizationKey, "description",
                ref generatedKeys, ref addedEntries);
        }

        EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Localization] 스킬 설명 키 {generatedKeys}개, 번역 항목 {addedEntries}개를 생성했습니다.");
    }

    private static void RegisterText(
        StringTableCollection collection,
        SkillData skill,
        string guid,
        string sourceText,
        ref string localizationKey,
        string textType,
        ref int generatedKeys,
        ref int addedEntries)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
            return;

        if (string.IsNullOrWhiteSpace(localizationKey))
        {
            localizationKey = $"skill.{textType}.{guid}";
            EditorUtility.SetDirty(skill);
            generatedKeys++;
        }

        foreach (Locale locale in LocalizationEditorSettings.GetLocales())
        {
            StringTable table = collection.GetTable(locale.Identifier) as StringTable;
            if (table == null || table.GetEntry(localizationKey) != null)
                continue;

            // 현재 텍스트를 초기 번역문으로 넣고 이후 언어별 테이블에서 번역한다.
            table.AddEntry(localizationKey, sourceText);
            EditorUtility.SetDirty(table);
            addedEntries++;
        }
    }
}
