namespace SharpMind.Api.Infrastructure;

public static class TextSearch
{
    public const string Escape = @"\";

    public const int MaxLength = 100;

    // A pattern for ILIKE that finds the text anywhere; the % and _ a user types are matched as plain characters.
    public static string Anywhere(string text) =>
        $"%{text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
}
