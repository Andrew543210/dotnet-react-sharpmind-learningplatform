using System.Diagnostics.CodeAnalysis;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Features;

// A refused request: the message is shown to the person, the status tells the client how to treat it.
public sealed class RuleException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public static class Rule
{
    public static RuleException Missing() => new(404, "Запис не знайдено або доступ відсутній.");

    public static void Require([DoesNotReturnIf(false)] bool condition, string message, int status = 400)
    {
        if (!condition) throw new RuleException(status, message);
    }

    public static void Require(Refusal? refusal)
    {
        if (refusal is not null)
            throw new RuleException(refusal.Kind == RefusalKind.Conflict ? 409 : 429, refusal.Message);
    }

    // A rule that answers with the reason of a refusal, or null when everything is in order.
    public static void RequireValid(string? error)
    {
        if (error is not null) throw new RuleException(400, error);
    }
}
