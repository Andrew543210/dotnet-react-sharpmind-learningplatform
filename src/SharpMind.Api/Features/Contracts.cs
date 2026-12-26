using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SharpMind.Api.Domain;
using static SharpMind.Api.Features.FieldErrors;

namespace SharpMind.Api.Features;

public sealed record RegisterRequest(
    [Display(Name = "Пошта"), Required(ErrorMessage = Empty), EmailAddress(ErrorMessage = NotAnEmail), MaxLength(254, ErrorMessage = TooLong)]
    string Email,
    [Display(Name = "Пароль"), Required(ErrorMessage = Empty), StringLength(128, MinimumLength = 15, ErrorMessage = WrongLength)]
    string Password,
    [Display(Name = "Повне ім’я"), Required(ErrorMessage = Empty), StringLength(120, MinimumLength = 2, ErrorMessage = WrongLength)]
    string FullName);

public sealed record LoginRequest(
    [Display(Name = "Пошта"), Required(ErrorMessage = Empty), EmailAddress(ErrorMessage = NotAnEmail), MaxLength(254, ErrorMessage = TooLong)]
    string Email,
    [Display(Name = "Пароль"), Required(ErrorMessage = Empty), MaxLength(128, ErrorMessage = TooLong)]
    string Password);

public sealed record PasswordRequest(
    [Display(Name = "Поточний пароль"), Required(ErrorMessage = Empty), MaxLength(128, ErrorMessage = TooLong)]
    string CurrentPassword,
    [Display(Name = "Новий пароль"), Required(ErrorMessage = Empty), StringLength(128, MinimumLength = 15, ErrorMessage = WrongLength)]
    string NewPassword);

public sealed record QuizRequest(Guid RequestId,
    [Display(Name = "Відповіді"), Required(ErrorMessage = Empty)]
    Dictionary<string, int> Answers);

public sealed record SubmissionRequest(Guid RequestId,
    [Display(Name = "Відповідь"), Required(ErrorMessage = Empty), StringLength(20000, MinimumLength = 80, ErrorMessage = WrongLength)]
    string Answer);

// A number or a switch left out of a request is refused: read as 0 or false it would lower a final grade or unblock an account.
public sealed record GradeRequest(
    [Display(Name = "Коректність"), Range(0, LearningRules.MaxCorrectness, ErrorMessage = OutOfRange)][property: JsonRequired]
    int Correctness,
    [Display(Name = "Обґрунтування"), Range(0, LearningRules.MaxReasoning, ErrorMessage = OutOfRange)][property: JsonRequired]
    int Reasoning,
    [Display(Name = "Перевірки"), Range(0, LearningRules.MaxTesting, ErrorMessage = OutOfRange)][property: JsonRequired]
    int Testing,
    [Display(Name = "Зрозумілість"), Range(0, LearningRules.MaxClarity, ErrorMessage = OutOfRange)][property: JsonRequired]
    int Clarity,
    [Display(Name = "Відгук"), Required(ErrorMessage = Empty), StringLength(3000, MinimumLength = 20, ErrorMessage = WrongLength)]
    string Feedback);

public sealed record EnrollmentDecision(
    [Display(Name = "Рішення"), Required(ErrorMessage = Empty), AllowedValues(EnrollmentStatus.Approved, EnrollmentStatus.Rejected, ErrorMessage = NotAllowed)]
    string Status,
    [Display(Name = "Причина"), Required(AllowEmptyStrings = true, ErrorMessage = Empty), MaxLength(1000, ErrorMessage = TooLong)]
    string Reason);

public sealed record TicketRequest(Guid RequestId,
    [Display(Name = "Тема"), Required(ErrorMessage = Empty), StringLength(120, MinimumLength = 5, ErrorMessage = WrongLength)]
    string Subject,
    [Display(Name = "Повідомлення"), Required(ErrorMessage = Empty), StringLength(4000, MinimumLength = 20, ErrorMessage = WrongLength)]
    string Message);

public sealed record ReplyRequest(
    [Display(Name = "Відповідь"), Required(ErrorMessage = Empty), StringLength(4000, MinimumLength = 20, ErrorMessage = WrongLength)]
    string Reply);

public sealed record UserUpdate(
    [Display(Name = "Роль"), Required(ErrorMessage = Empty), AllowedValues(AppRoles.Student, AppRoles.Mentor, AppRoles.Admin, ErrorMessage = NotAllowed)]
    string Role,
    [property: JsonRequired] bool IsDisabled,
    [Display(Name = "Попередня роль"), Required(ErrorMessage = Empty)]
    string PreviousRole,
    [property: JsonRequired] bool WasDisabled);

public sealed record AssignmentRequest(
    [Display(Name = "Ментор"), Required(ErrorMessage = Empty)]
    string MentorId,
    [property: JsonRequired] int Version);

public sealed record CourseRequest(
    [Display(Name = "Адреса курсу"), Required(ErrorMessage = Empty), RegularExpression(Course.SlugPattern, ErrorMessage = NotAllowed), MaxLength(100, ErrorMessage = TooLong)]
    string Slug,
    [Display(Name = "Назва"), Required(ErrorMessage = Empty), StringLength(160, MinimumLength = 5, ErrorMessage = WrongLength)]
    string Title,
    [Display(Name = "Опис"), Required(ErrorMessage = Empty), StringLength(2400, MinimumLength = 40, ErrorMessage = WrongLength)]
    string Description,
    [Display(Name = "Напрям"), Required(ErrorMessage = Empty), AllowedValues(CourseTopics.Programming, CourseTopics.WebDevelopment, CourseTopics.DataScience, CourseTopics.DevOps, ErrorMessage = NotAllowed)]
    string Topic,
    [Display(Name = "Рівень"), Required(ErrorMessage = Empty), AllowedValues(CourseLevels.Beginner, CourseLevels.Intermediate, CourseLevels.Advanced, ErrorMessage = NotAllowed)]
    string Level,
    [Display(Name = "Програма"), Required(ErrorMessage = Empty)]
    Curriculum Content,
    [property: JsonRequired] int Version);
