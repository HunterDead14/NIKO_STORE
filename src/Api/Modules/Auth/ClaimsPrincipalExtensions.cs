using System.Security.Claims;
using Domain.Users;

namespace Api.Modules.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal principal)
        => Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;

    public static bool IsAdmin(this ClaimsPrincipal principal)
        => principal.IsInRole(UserRole.Admin.ToString());
}
