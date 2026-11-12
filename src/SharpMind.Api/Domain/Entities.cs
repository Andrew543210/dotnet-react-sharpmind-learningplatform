using Microsoft.AspNetCore.Identity;

namespace SharpMind.Api.Domain;

public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public string Role { get; set; } = AppRoles.Student;
    public bool IsDisabled { get; set; }
}
