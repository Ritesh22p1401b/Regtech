using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Infrastructure.Auditing
{
    public sealed class AuditChainVerification
    {
        internal AuditChainVerification(long eventsChecked, long? firstBrokenEventId, string reason)
        {
            EventsChecked = eventsChecked;
            FirstBrokenEventId = firstBrokenEventId;
            Reason = reason;
        }

        public long EventsChecked { get; }
        public long? FirstBrokenEventId { get; }
        public string Reason { get; }
        public bool IsIntact => FirstBrokenEventId == null;
    }

    /// <summary>Recomputes the audit hash chain and reports the first event that does not match.</summary>
    public static class AuditChainVerifier
    {
        public static AuditChainVerification Verify(IEnumerable<AuditEvent> eventsInIdOrder)
        {
            string previousHash = null;
            long count = 0;
            foreach (var e in eventsInIdOrder)
            {
                count++;
                if (e.PreviousHash != previousHash)
                {
                    return new AuditChainVerification(count, e.Id, "PreviousHash does not match the preceding event.");
                }
                if (AuditEventHasher.Compute(e, previousHash) != e.Hash)
                {
                    return new AuditChainVerification(count, e.Id, "Hash does not match the event's contents.");
                }
                previousHash = e.Hash;
            }
            return new AuditChainVerification(count, null, null);
        }

        public static AuditChainVerification Verify(ReguAuditDbContext db) =>
            Verify(db.AuditEvents.AsNoTracking().OrderBy(e => e.Id).AsEnumerable());
    }
}
