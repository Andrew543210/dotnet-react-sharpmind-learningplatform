namespace SharpMind.Api.Features;

// A refused request: the message is shown to the person, the status tells the client how to treat it.
public sealed class RuleException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public static class Rule
{
    public static RuleException Missing() => new(404, "Запис не знайдено або доступ відсутній.");
}
