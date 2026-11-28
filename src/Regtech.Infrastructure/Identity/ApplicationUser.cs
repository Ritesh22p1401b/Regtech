using System;
using Microsoft.AspNet.Identity.EntityFramework;

namespace Regtech.Infrastructure.Identity
{
    /// <summary>ASP.NET Identity 2 user. The email address is also the user name.</summary>
    public class ApplicationUser : IdentityUser
    {
        public const int DisplayNameMaxLength = 200;

        public string DisplayName { get; set; }
        public DateTime CreatedUtc { get; set; }
    }

    public static class PlatformRoles
    {
        public const string PlatformAdministrator = "PlatformAdministrator";
    }
}
