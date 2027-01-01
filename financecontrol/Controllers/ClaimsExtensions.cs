using System.Security.Claims;

namespace FinanceControl.Controllers
{
    public static class ClaimsExtensions
    {
        public static Guid GetUserId(this ClaimsPrincipal user) =>
            Guid.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    }
}
