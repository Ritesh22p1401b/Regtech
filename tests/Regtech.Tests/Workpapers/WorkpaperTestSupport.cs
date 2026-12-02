using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using Regtech.Application;
using Regtech.Application.Workpapers;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Workpapers;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;

namespace Regtech.Tests.Workpapers
{
    /// <summary>
    /// A synthetic tenant with a concurrent-audit engagement: the manager leads, the auditor tests, the reviewer manager reviews,
    /// plus a read-only member. Procedures, populations and amounts are TEST values, not bank data.
    /// </summary>
    internal sealed class WorkWorld
    {
        public Tenant T;
        public Guid Engagement;
        public string ReadOnly;

        public static WorkWorld Create(Tenant tenant = null)
        {
            var w = new WorkWorld { T = tenant ?? TestWorld.CreateTenant() };
            w.Engagement = TestWorld.CreateEngagement(w.T);
            using (var app = TestWorld.As(w.T.OrgAdmin))
            {
                w.ReadOnly = TestWorld.NewUser("Workpaper Read Only");
                app.Organisations.AddMember(w.T.OrganisationId, TestWorld.EmailOf(w.ReadOnly), "Workpaper Read Only", null, OrganisationRole.Auditor);
            }
            using (var app = TestWorld.As(w.T.Manager))
            {
                app.Engagements.SetScope(w.Engagement, new[] { w.T.BranchA });
                app.Engagements.AddTeamMember(w.Engagement, w.T.Auditor, EngagementRole.Auditor);
                app.Engagements.AddTeamMember(w.Engagement, w.T.ReviewerManager, EngagementRole.Reviewer);
                app.Engagements.AddTeamMember(w.Engagement, w.ReadOnly, EngagementRole.ReadOnly);
            }
            return w;
        }

        public static ReguAuditApplication As(string user) => TestWorld.As(user);

        public static ProcedureInput Complete(string code, bool physical = false, SamplingMethod method = SamplingMethod.Random, decimal tolerance = 0m,
            AuditType type = AuditType.ConcurrentAudit, EntityCategory category = EntityCategory.CommercialBank) => new ProcedureInput
        {
            Code = code, Area = "Synthetic area", Title = "Synthetic procedure " + code,
            Objective = "Synthetic objective.", Criterion = "Synthetic bank policy criterion (test value).", RequiredEvidence = "Synthetic voucher extract.",
            Population = "Synthetic transactions of the period.", SamplingMethod = method, TestSteps = "1. Agree the voucher to the ledger.",
            ExpectedResult = "Each voucher agrees to the ledger.", ExceptionConditions = "Any difference.", Limitations = "Synthetic data only.",
            SourceNote = "Synthetic test source", AuditTypes = new List<AuditType> { type }, EntityCategories = new List<EntityCategory> { category },
            RequiresPhysicalVerification = physical, ValueTolerance = tolerance
        };

        /// <summary>Created by the auditor, approved by the manager.</summary>
        public Guid ApprovedProcedure(bool physical = false, SamplingMethod method = SamplingMethod.Random, decimal tolerance = 0m,
            AuditType type = AuditType.ConcurrentAudit, EntityCategory category = EntityCategory.CommercialBank)
        {
            Guid id;
            using (var app = As(T.Auditor)) id = app.Workpapers.CreateProcedure(T.OrganisationId, Complete(TestWorld.Unique("PR"), physical, method, tolerance, type, category));
            using (var app = As(T.Manager)) app.Workpapers.ApproveProcedure(id, app.Workpapers.GetProcedure(id).RowVersion);
            return id;
        }

        public Guid Workpaper(Guid procedure, Guid? step = null)
        {
            using (var app = As(T.Auditor))
                return app.Workpapers.CreateWorkpaper(Engagement, new WorkpaperCreateInput { ProcedureId = procedure, ProgrammeStepId = step, BusinessUnitId = T.BranchA });
        }

        public static void Population(ReguAuditApplication app, Guid wp, int size, SamplingMethod method = SamplingMethod.Random, string rationale = null)
        {
            app.Workpapers.UpdatePopulation(wp, new WorkpaperPopulationInput
            {
                PopulationDescription = "Synthetic vouchers, July–September 2026", PopulationSource = "Synthetic CBS extract SYN-EXT-01",
                PopulationSize = size, CompletenessNote = "Synthetic: count agreed to the extract control total.", SamplingMethod = method, SamplingRationale = rationale
            }, app.Workpapers.GetWorkpaper(wp).RowVersion);
        }

        /// <summary>Draws a random sample and passes every item, writes the narrative; ready to submit (unless physical verification is needed).</summary>
        public Guid ReadyWorkpaper(Guid procedure, int population = 200, int sample = 5, int seed = 99)
        {
            var wp = Workpaper(procedure);
            using (var app = As(T.Auditor))
            {
                Population(app, wp, population);
                app.Workpapers.DrawSample(wp, sample, seed, app.Workpapers.GetWorkpaper(wp).RowVersion);
                foreach (var item in app.Workpapers.GetWorkpaper(wp).Items)
                    app.Workpapers.RecordResult(wp, item.Id, new SampleResultInput { ItemReference = "SYN-V-" + item.PopulationIndex, Result = SampleResult.Pass, Note = "Agreed." });
                app.Workpapers.SaveNarrative(wp, "Synthetic narrative: sampled vouchers agree to the ledger.", app.Workpapers.GetWorkpaper(wp).RowVersion);
            }
            return wp;
        }

        public static void Sql(string sql, params SqlParameter[] parameters)
        {
            using (var c = new SqlConnection(TestDatabase.ConnectionString))
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddRange(parameters);
                c.Open();
                cmd.ExecuteNonQuery();
            }
        }
    }
}
