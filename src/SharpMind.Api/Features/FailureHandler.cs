using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

// Turns every failure into a problem response in Ukrainian; an unexpected one is logged under the identifier the response carries.
public sealed class FailureHandler(ILogger<FailureHandler> logger) : IExceptionHandler
{
    public const string BadFormat = "Запит має некоректний формат. Оновіть сторінку й повторіть дію.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            RuleException refused => (refused.Status, refused.Message),
            AntiforgeryValidationException => (400, "Оновіть сторінку та повторіть дію."),
            BadHttpRequestException { StatusCode: 413 } => (413, "Запит завеликий."),
            // The framework's own message is English and names types of the code.
            BadHttpRequestException unreadable => (unreadable.StatusCode, BadFormat),
            DbUpdateConcurrencyException => (409, "Дані змінилися. Оновіть сторінку."),
            _ when SqlState(exception) == PostgresErrorCodes.UniqueViolation => (409, "Такий запис уже існує. Оновіть сторінку."),
            // PostgreSQL has no place for the NUL character, neither in text nor in jsonb.
            _ when SqlState(exception) is PostgresErrorCodes.CharacterNotInRepertoire or PostgresErrorCodes.UntranslatableCharacter =>
                (400, "Текст містить символи, які неможливо зберегти."),
            _ => (500, "Не вдалося виконати запит. Спробуйте ще раз.")
        };
        if (status == 500) logger.RequestFailed(exception, httpContext.TraceIdentifier);
        await Results.Problem(statusCode: status, title: title, extensions: new Dictionary<string, object?> { ["traceId"] = httpContext.TraceIdentifier })
            .ExecuteAsync(httpContext);
        return true;
    }

    private static string? SqlState(Exception exception) => (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState;
}
