using System;

namespace Regtech.Application.Account
{
    /// <summary>Absolute sign-in session limit (Phase 12, H2). Pure; the web host supplies the recorded sign-in time.</summary>
    public static class SessionPolicy
    {
        /// <summary>Clock skew tolerated for a sign-in time slightly in the future (another server's clock).</summary>
        public static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

        public static bool WithinLimit(DateTimeOffset? signedIn, DateTimeOffset now, TimeSpan maximum)
        {
            if (!signedIn.HasValue || maximum <= TimeSpan.Zero) return false;
            if (signedIn.Value > now + FutureTolerance) return false;
            return now - signedIn.Value <= maximum;
        }
    }
}
