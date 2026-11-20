using System.ComponentModel.DataAnnotations;

namespace SharpMind.Api.Features;

public sealed record RegisterRequest([Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 15)] string Password,
    [Required, StringLength(120, MinimumLength = 2)] string FullName);
public sealed record LoginRequest([Required, EmailAddress, MaxLength(254)] string Email, [Required, MaxLength(128)] string Password);
public sealed record PasswordRequest([Required, MaxLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 15)] string NewPassword);
public sealed record QuizRequest(Guid RequestId, [Required] Dictionary<string, int> Answers);
public sealed record SubmissionRequest(Guid RequestId, [Required, StringLength(20000, MinimumLength = 80)] string Answer);
