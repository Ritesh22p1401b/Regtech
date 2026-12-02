using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;

namespace Regtech.Application.Library
{
    internal sealed class AgentClause
    {
        public Guid ClauseId { get; set; }
        public string Citation { get; set; }
        public string Heading { get; set; }
        public string VerbatimText { get; set; }
        public DateTime AppliesFrom { get; set; }
        public DateTime AppliesTo { get; set; }
    }

    internal sealed class AgentClauseApplicability
    {
        public Guid ClauseId { get; set; }
        public string Citation { get; set; }
        public EntityCategory EntityCategory { get; set; }
        public IReadOnlyList<EntityCategory> VersionScope { get; set; }
        public bool AppliesToCategory { get; set; }
        public DateTime? OverlapFrom { get; set; }
        public DateTime? OverlapTo { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public bool IsVerifiedAndPublished { get; set; }
    }

    public sealed partial class RegulatoryLibraryService
    {
        private sealed class ApplicableVersion
        {
            public DocumentVersion Version;
            public RegulatoryDocument Document;
            public DateTime From;
            public DateTime To;
        }

        /// <summary>Published versions in scope for the engagement's entity category whose dates overlap its period.</summary>
        private List<ApplicableVersion> ApplicableVersions(Guid engagementId, string operation, out EntityCategory category, out DateTime start, out DateTime end)
        {
            var engagement = Access.LoadEngagement(engagementId, operation).Engagement;
            var entityId = engagement.RegulatedEntityId;
            category = Db.RegulatedEntities.AsNoTracking().Where(e => e.Id == entityId).Select(e => e.Category).Single();
            start = engagement.PeriodStart;
            end = engagement.PeriodEnd;

            var docs = Db.RegulatoryDocuments.AsNoTracking().ToDictionary(d => d.Id);
            var published = Db.DocumentVersions.AsNoTracking().Where(v => v.Status == VersionStatus.Published).ToList();
            var ids = published.Select(v => v.Id).ToList();
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => ids.Contains(s.VersionId)).ToList()
                .GroupBy(s => s.VersionId).ToDictionary(g => g.Key, g => g.Select(s => s.Category).ToList());

            var result = new List<ApplicableVersion>();
            foreach (var version in published)
            {
                var doc = docs[version.DocumentId];
                scopes.TryGetValue(version.Id, out var categories);
                if (!RegulatoryRules.AppliesToCategory(categories ?? new List<EntityCategory>(), category)) continue;
                var overlap = RegulatoryRules.OverlapWithPeriod(version, doc, start, end);
                if (overlap == null) continue;
                result.Add(new ApplicableVersion { Version = version, Document = doc, From = overlap.Value.From, To = overlap.Value.To });
            }
            return result;
        }

        /// <summary>
        /// Verified clauses of published versions that apply to the engagement's entity category and period, matching
        /// <paramref name="query"/> in their text or heading. Never returns draft or unverified text.
        /// </summary>
        internal IReadOnlyList<AgentClause> SearchClausesForAgent(Guid engagementId, string query, int limit)
        {
            var versions = ApplicableVersions(engagementId, "AgentSearchClauses", out _, out _, out _);
            if (versions.Count == 0) return new AgentClause[0];
            var byId = versions.ToDictionary(v => v.Version.Id);
            var ids = byId.Keys.ToList();
            var text = query;
            var matches = Db.Clauses.AsNoTracking()
                .Where(c => ids.Contains(c.VersionId) && c.Status == ClauseStatus.Verified && (c.VerbatimText.Contains(text) || c.Heading.Contains(text)))
                .OrderBy(c => c.VersionId).ThenBy(c => c.Sequence)
                .Take(limit)
                .ToList();
            return matches.Select(c =>
            {
                var v = byId[c.VersionId];
                return new AgentClause
                {
                    ClauseId = c.Id,
                    Citation = Cite(v.Document, v.Version, c),
                    Heading = c.Heading,
                    VerbatimText = c.VerbatimText,
                    AppliesFrom = v.From,
                    AppliesTo = v.To
                };
            }).ToList();
        }

        /// <summary>Deterministic applicability of one clause to the engagement (category scope and effective-date overlap).</summary>
        internal AgentClauseApplicability ClauseApplicabilityForAgent(Guid engagementId, Guid clauseId)
        {
            var engagement = Access.LoadEngagement(engagementId, "AgentClauseApplicability").Engagement;
            var clause = Db.Clauses.AsNoTracking().SingleOrDefault(c => c.Id == clauseId);
            if (clause == null) throw Access.Deny(engagement.OrganisationId, "Clause", clauseId, "AgentClauseApplicability: not found");
            var version = Db.DocumentVersions.AsNoTracking().Single(v => v.Id == clause.VersionId);
            var doc = Db.RegulatoryDocuments.AsNoTracking().Single(d => d.Id == version.DocumentId);
            var entityId = engagement.RegulatedEntityId;
            var category = Db.RegulatedEntities.AsNoTracking().Where(e => e.Id == entityId).Select(e => e.Category).Single();
            var versionId = version.Id;
            var scope = Db.VersionEntityScopes.AsNoTracking().Where(s => s.VersionId == versionId).Select(s => s.Category).ToList().OrderBy(c => c).ToList();
            var overlap = RegulatoryRules.OverlapWithPeriod(version, doc, engagement.PeriodStart, engagement.PeriodEnd);
            return new AgentClauseApplicability
            {
                ClauseId = clause.Id,
                Citation = Cite(doc, version, clause),
                EntityCategory = category,
                VersionScope = scope,
                AppliesToCategory = RegulatoryRules.AppliesToCategory(scope, category),
                OverlapFrom = overlap?.From,
                OverlapTo = overlap?.To,
                PeriodStart = engagement.PeriodStart,
                PeriodEnd = engagement.PeriodEnd,
                IsVerifiedAndPublished = clause.Status == ClauseStatus.Verified && version.Status == VersionStatus.Published
            };
        }

        /// <summary>
        /// Citations that are valid for the engagement: a verified clause of a published version whose scope includes the entity's
        /// category and whose effective dates overlap the engagement period. Every other id is returned in <paramref name="refused"/>
        /// with the reason (a superseded or not-yet-effective version, another category, or not verified and published).
        /// The caller has already checked access to the engagement.
        /// </summary>
        internal IReadOnlyDictionary<Guid, string> ApplicableCitations(Guid engagementId, IEnumerable<Guid> clauseIds, out IReadOnlyDictionary<Guid, string> refused)
        {
            var ids = clauseIds.Distinct().ToList();
            var valid = ValidCitations(ids);
            var result = new Dictionary<Guid, string>();
            var reasons = new Dictionary<Guid, string>();
            refused = reasons;
            foreach (var id in ids.Where(i => !valid.ContainsKey(i))) reasons[id] = "not a verified clause of a published version";
            if (valid.Count == 0) return result;
            var engagement = Db.Engagements.AsNoTracking().Single(x => x.Id == engagementId);
            var entityId = engagement.RegulatedEntityId;
            var category = Db.RegulatedEntities.AsNoTracking().Where(x => x.Id == entityId).Select(x => x.Category).Single();
            var validIds = valid.Keys.ToList();
            var versionOf = Db.Clauses.AsNoTracking().Where(c => validIds.Contains(c.Id)).Select(c => new { c.Id, c.VersionId }).ToList().ToDictionary(c => c.Id, c => c.VersionId);
            var versionIds = versionOf.Values.Distinct().ToList();
            var versions = Db.DocumentVersions.AsNoTracking().Where(v => versionIds.Contains(v.Id)).ToList().ToDictionary(v => v.Id);
            var docIds = versions.Values.Select(v => v.DocumentId).Distinct().ToList();
            var docs = Db.RegulatoryDocuments.AsNoTracking().Where(d => docIds.Contains(d.Id)).ToList().ToDictionary(d => d.Id);
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => versionIds.Contains(s.VersionId)).ToList().ToLookup(s => s.VersionId, s => s.Category);
            foreach (var kv in valid)
            {
                var version = versions[versionOf[kv.Key]];
                if (!RegulatoryRules.AppliesToCategory(scopes[version.Id], category))
                    reasons[kv.Key] = kv.Value + ": the version's scope does not include the entity's category";
                else if (RegulatoryRules.OverlapWithPeriod(version, docs[version.DocumentId], engagement.PeriodStart, engagement.PeriodEnd) == null)
                    reasons[kv.Key] = kv.Value + ": the version was not in force during the engagement period (superseded, withdrawn or not yet effective)";
                else
                    result[kv.Key] = kv.Value;
            }
            return result;
        }

        /// <summary>The citation text of each id that is still a verified clause of a published version (others are omitted).</summary>
        internal IReadOnlyDictionary<Guid, string> ValidCitations(IEnumerable<Guid> clauseIds)
        {
            var ids = clauseIds.Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<Guid, string>();
            var clauses = Db.Clauses.AsNoTracking().Where(c => ids.Contains(c.Id) && c.Status == ClauseStatus.Verified).ToList();
            var versionIds = clauses.Select(c => c.VersionId).Distinct().ToList();
            var versions = Db.DocumentVersions.AsNoTracking().Where(v => versionIds.Contains(v.Id) && v.Status == VersionStatus.Published).ToDictionary(v => v.Id);
            var docIds = versions.Values.Select(v => v.DocumentId).Distinct().ToList();
            var docs = Db.RegulatoryDocuments.AsNoTracking().Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id);
            return clauses.Where(c => versions.ContainsKey(c.VersionId))
                .ToDictionary(c => c.Id, c => Cite(docs[versions[c.VersionId].DocumentId], versions[c.VersionId], c));
        }
    }
}
