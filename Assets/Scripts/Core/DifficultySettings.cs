using UnityEngine;

public enum GameDifficulty
{
    /// <summary>쉬움</summary>
    Apocalypse = 0,

    /// <summary>보통</summary>
    PostApocalypse = 1,

    /// <summary>어려움</summary>
    ExtremeApocalypse = 2
}

/// <summary>
/// 난이도별 표시 키와 적 능력치 배율을 정의한다.
/// - 아포칼립스 (쉬움): 적 모든 능력치 75%
/// - 포스트 아포칼립스 (보통): 적 모든 능력치 100% (기본)
/// - 익스트림 아포칼립스 (어려움): 적 모든 능력치 125%
/// </summary>
public static class DifficultySettings
{
    public const string TitleKey = "DifficultySelectTitle";
    public const string CancelKey = "Cancel";

    public static string GetDisplayName(GameDifficulty difficulty)
    {
        string key = difficulty switch
        {
            GameDifficulty.Apocalypse => "DifficultyApocalypse",
            GameDifficulty.ExtremeApocalypse => "DifficultyExtremeApocalypse",
            _ => "DifficultyPostApocalypse"
        };

        return LocalizationManager.GetLocalizedString(key);
    }

    public static string GetDescription(GameDifficulty difficulty)
    {
        string key = difficulty switch
        {
            GameDifficulty.Apocalypse => "DifficultyApocalypseDesc",
            GameDifficulty.ExtremeApocalypse => "DifficultyExtremeApocalypseDesc",
            _ => "DifficultyPostApocalypseDesc"
        };

        return LocalizationManager.GetLocalizedString(key);
    }

    public static float GetEnemyStatMultiplier(GameDifficulty difficulty) => difficulty switch
    {
        GameDifficulty.Apocalypse => 0.75f,
        GameDifficulty.ExtremeApocalypse => 1.25f,
        _ => 1.00f
    };
}
