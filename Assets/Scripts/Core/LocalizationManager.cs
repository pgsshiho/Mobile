
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class LocalizationManager
{
    private static Locale cachedLocale;
    private static StringTable cachedStringTable;
    private static bool hasLoadedDefaultLocaleTable;

    private static StringTable GetActiveStringTable()
    {
        var initOp = LocalizationSettings.InitializationOperation;
        if (!initOp.IsDone)
            initOp.WaitForCompletion();

        Locale locale = LocalizationSettings.SelectedLocale;
        if (cachedStringTable != null &&
            (locale != null ? cachedLocale == locale : hasLoadedDefaultLocaleTable && cachedLocale == null))
        {
            return cachedStringTable;
        }

        StringTable table = locale != null
            ? LocalizationSettings.StringDatabase.GetTable("En", locale)
            : LocalizationSettings.StringDatabase.GetTable("En");

        if (table == null)
        {
            var tableOp = locale != null
                ? LocalizationSettings.StringDatabase.GetTableAsync("En", locale)
                : LocalizationSettings.StringDatabase.GetTableAsync("En");
            table = tableOp.WaitForCompletion();
        }

        cachedLocale = locale;
        cachedStringTable = table;
        hasLoadedDefaultLocaleTable = table != null && locale == null;
        return table;
    }

    private static StringTableEntry GetEntryOrNull(string key)
    {
        StringTable table = GetActiveStringTable();
        if (table == null)
        {
            Debug.LogWarning("Localization Table 'En'를 찾을 수 없습니다.");
            return null;
        }

        StringTableEntry entry = table.GetEntry(key);
        if (entry == null)
        {
            Debug.LogWarning($"Localization Key '{key}'를 찾을 수 없습니다.");
            return null;
        }

        return entry;
    }

    /// <summary>
    /// 키가 존재할 때만 번역문을 반환합니다. UI의 안전한 원문 폴백에 사용하며,
    /// 누락된 키로 로그가 반복 출력되는 것을 막습니다.
    /// </summary>
    public static bool TryGetLocalizedString(string key, out string localized)
    {
        localized = key;

        if (string.IsNullOrEmpty(key))
            return false;

        StringTable table = GetActiveStringTable();
        if (table == null)
            return false;

        StringTableEntry entry = table.GetEntry(key);
        if (entry == null)
            return false;

        localized = entry.GetLocalizedString();
        return true;
    }

    /// <summary>
    /// 문자열을 Localization Table의 Key로 사용해 번역된 문자열을 반환한다.
    /// </summary>
    public static string GetLocalizedString(string key)
    {
        if (string.IsNullOrEmpty(key))
            return string.Empty;

        StringTableEntry entry = GetEntryOrNull(key);
        return entry != null ? entry.GetLocalizedString() : key;
    }

    public static string GetLocalizedString(string key, params object[] arguments)
    {
        if (string.IsNullOrEmpty(key))
            return string.Empty;

        StringTableEntry entry = GetEntryOrNull(key);
        return entry != null ? entry.GetLocalizedString(arguments) : key;
    }
}
