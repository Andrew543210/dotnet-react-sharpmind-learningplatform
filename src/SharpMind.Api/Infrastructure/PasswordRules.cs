using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

// Length alone lets through passwords that are guessed first: well-known ones, one piece repeated, or the person's own name and address.
public sealed partial class PasswordRules : IPasswordValidator<AppUser>
{
    public const string TooPredictable = "Цей пароль легко вгадати. Оберіть фразу без своєї пошти, імені, назви сайту та поширених комбінацій.";
    private const int OwnPart = 8;
    private static readonly HashSet<string> Common = ReadCommon();

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password) =>
        Task.FromResult(password is null || !IsPredictable(password, user) ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = nameof(TooPredictable), Description = TooPredictable }));

    private static bool IsPredictable(string password, AppUser user)
    {
        if (Common.Contains(password) || Repetition().IsMatch(password.ToUpperInvariant())) return true;
        // Known words may be part of a long phrase, but enough of the password has to be the person's own.
        var rest = KnownWords(user).Aggregate(password, (left, word) => left.Replace(word, "", StringComparison.OrdinalIgnoreCase));
        return rest.Length < OwnPart;
    }

    private static IEnumerable<string> KnownWords(AppUser user)
    {
        var email = user.Email ?? "";
        string[] words = [email, email.Split('@')[0], user.FullName, .. user.FullName.Split(' '), "sharpmind"];
        return words.Where(w => w.Length > 2);
    }

    private static HashSet<string> ReadCommon()
    {
        using var file = typeof(PasswordRules).Assembly.GetManifestResourceStream("common-passwords.txt")!;
        using var reader = new StreamReader(file);
        return reader.ReadToEnd().Split('\n').Where(line => !line.StartsWith('#')).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\A(.+?)\1+\z")]
    private static partial Regex Repetition();
}
