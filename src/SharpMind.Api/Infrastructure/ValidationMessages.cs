using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace SharpMind.Api.Infrastructure;

// Validation errors are shown to people as they are, so every attribute gets a Ukrainian message and a Ukrainian field name.
public sealed class ValidationMessages : IValidationMetadataProvider, IDisplayMetadataProvider
{
    public const string BadFormat = "Запит має некоректний формат. Оновіть сторінку й повторіть дію.";

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Email"] = "Пошта",
        ["Password"] = "Пароль",
        ["CurrentPassword"] = "Поточний пароль",
        ["NewPassword"] = "Новий пароль",
        ["FullName"] = "Повне ім’я",
        ["Answer"] = "Відповідь",
        ["Answers"] = "Відповіді",
        ["Correctness"] = "Правильність",
        ["Reasoning"] = "Обґрунтування",
        ["Testing"] = "Перевірка",
        ["Clarity"] = "Зрозумілість",
        ["Feedback"] = "Відгук",
        ["Status"] = "Рішення",
        ["Reason"] = "Причина",
        ["Subject"] = "Тема",
        ["Message"] = "Повідомлення",
        ["Reply"] = "Відповідь",
        ["Role"] = "Роль",
        ["MentorId"] = "Ментор",
        ["Slug"] = "Адреса курсу",
        ["Title"] = "Назва",
        ["Description"] = "Опис",
        ["Topic"] = "Напрям",
        ["Level"] = "Рівень",
        ["Content"] = "Програма"
    };

    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.Name is { } name && Names.TryGetValue(name, out var label)) context.DisplayMetadata.DisplayName = () => label;
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        // ValidatorMetadata also holds the Required that MVC adds to every non-nullable string. The contracts set no messages
        // of their own, and the getter already returns the English default, so each message is replaced outright.
        foreach (var attribute in context.Attributes.Concat(context.ValidationMetadata.ValidatorMetadata).OfType<ValidationAttribute>().Distinct())
            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => "Заповніть поле «{0}».",
                StringLengthAttribute { MinimumLength: > 0 } => "Поле «{0}» має містити від {2} до {1} символів.",
                StringLengthAttribute or MaxLengthAttribute => "Поле «{0}» може містити до {1} символів.",
                RangeAttribute => "Поле «{0}» має бути від {1} до {2}.",
                EmailAddressAttribute => "Укажіть правильну адресу пошти.",
                _ => "Поле «{0}» має неприпустиме значення."
            };
    }

    // Unreadable JSON produces parser messages in English with type names; people get one plain sentence instead.
    public static IActionResult Problem(ActionContext context)
    {
        var errors = context.ModelState.Where(e => e.Value is { Errors.Count: > 0 }).ToArray();
        var broken = errors.Any(e => e.Key.StartsWith('$') || e.Value!.Errors.Any(x => x.Exception is not null)
            || context.ActionDescriptor.Parameters.Any(p => p.Name == e.Key));
        var details = broken
            ? new ValidationProblemDetails { Title = BadFormat }
            : new ValidationProblemDetails(errors.ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray()))
            { Title = "Перевірте заповнені поля." };
        details.Status = 400;
        return new BadRequestObjectResult(details) { ContentTypes = { "application/problem+json" } };
    }
}
