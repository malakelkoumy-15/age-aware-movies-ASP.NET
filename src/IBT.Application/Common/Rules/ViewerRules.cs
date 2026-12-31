using System.Text.RegularExpressions;

namespace IBT.Application.Common.Rules;

// The rules about viewers, in one place. Same groups and texts as in recommender/core.py.
public static class ViewerRules
{
    public const int MinAge = 3;
    public const int MaxAge = 99;
    public const string AgeMessage = "Enter an age between 3 and 99. It decides which films can be shown.";
    public const string NameMessage = "Use 3–40 letters, numbers, dots, dashes or underscores for the name.";
    public const string GenderMessage = "Gender must be F, M or empty.";

    public static string Tier(int age) => age < 7 ? "under 7" : age < 13 ? "7-12" : age < 18 ? "13-17" : "18+";

    public static string TierText(int age) => Tier(age) switch
    {
        "under 7" => "Under 7: G (and TV-Y, TV-G) only; PG, PG-13, R and unrated titles hidden",
        "7-12" => "7–12: G and PG (and TV-Y to TV-PG); PG-13, R and unrated titles hidden",
        "13-17" => "13–17: G, PG, PG-13 (and TV-Y to TV-14); R, NC-17 and unrated titles hidden",
        _ => "18+: no age filter"
    };

    // Children under 13 rate films on the poster grid.
    public static bool UsesGrid(int age) => age < 13;

    public static bool IsValidName(string? name) => Regex.IsMatch(name?.Trim() ?? "", @"^[A-Za-z0-9_.\-]{3,40}\z");

    // Optional. Empty means "prefer not to say".
    public static bool IsValidGender(string? gender) => gender is null or "" or "F" or "M";
}
