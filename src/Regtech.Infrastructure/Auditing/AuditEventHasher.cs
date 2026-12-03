using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Regtech.Domain.Auditing;

namespace Regtech.Infrastructure.Auditing
{
    /// <summary>
    /// Computes the SHA-256 chain hash of an audit event: Hash = SHA256(PreviousHash + canonical fields).
    /// Fields are length-prefixed so that values containing the separator cannot collide.
    /// </summary>
    public static class AuditEventHasher
    {
        public static string Compute(AuditEvent e, string previousHash)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));

            var canonical = new StringBuilder();
            Append(canonical, previousHash);
            Append(canonical, e.OccurredUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture));
            Append(canonical, e.OrganisationId?.ToString("D"));
            Append(canonical, e.ActorUserId);
            Append(canonical, e.Action);
            Append(canonical, e.EntityType);
            Append(canonical, e.EntityId);
            Append(canonical, e.Details);

            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical.ToString()));
                var hex = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static void Append(StringBuilder sb, string value)
        {
            if (value == null)
            {
                sb.Append("-1:");
                return;
            }
            sb.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
        }
    }
}
