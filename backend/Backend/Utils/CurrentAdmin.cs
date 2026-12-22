using System.Security.Claims;

namespace ProfkomBackend.Utils
{
    public static class CurrentAdmin
    {
        public static bool TryGetId(ClaimsPrincipal user, out int adminId)
        {
            adminId = 0;
            var claim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out adminId);
        }
    }
}
