using System;
using System.Linq;
using Regtech.Application;
using Regtech.Application.Risk;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;
using Regtech.Tests.Scenarios;

namespace Regtech.Tests.Risk
{
    /// <summary>
    /// A synthetic tenant set up for risk tests. Frequencies and the maximum interval below are TEST values chosen for
    /// these tests only; RBI prescribes no numbers (paras 10, 23) and the product seeds none.
    /// </summary>
    internal sealed class RiskWorld
    {
        public const string SyntheticBoardRef = "SYNTHETIC-ACB-RES-001";

        public Tenant T;
        public string RiskManager;
        public string ReadOnly;
        public Guid SfbEntity;

        public static RiskWorld Create(Tenant tenant = null)
        {
            var w = new RiskWorld { T = tenant ?? TestWorld.CreateTenant() };
            using (var app = TestWorld.As(w.T.OrgAdmin))
            {
                w.RiskManager = TestWorld.NewUser("Risk Manager");
                app.Organisations.AddMember(w.T.OrganisationId, TestWorld.EmailOf(w.RiskManager), "Risk Manager", null, OrganisationRole.RiskManager);
                w.ReadOnly = TestWorld.NewUser("Risk Read Only");
                app.Organisations.AddMember(w.T.OrganisationId, TestWorld.EmailOf(w.ReadOnly), "Risk Read Only", null, OrganisationRole.ReadOnlyReviewer);
                w.SfbEntity = app.Organisations.CreateEntity(w.T.OrganisationId, TestWorld.Unique("Synthetic SFB Ltd"), "SSFB", EntityCategory.SmallFinanceBank, "IN", null);
            }
            return w;
        }

        public static ReguAuditApplication As(string user) => TestWorld.As(user);

        /// <summary>Creates, completes, submits (manager) and approves (partner) an RBI-basis methodology for the commercial bank.</summary>
        public Guid ApprovedMethodology(Action<MethodologySettingsInput> adjust = null)
        {
            Guid id;
            using (var app = As(T.Manager))
            {
                id = app.Risk.CreateMethodology(T.EntityId, MethodologyBasis.RbiIafDirections2026, "Synthetic RBIA methodology");
                var d = app.Risk.GetMethodology(id);
                var s = d.Settings;
                s.MaxIntervalMonths = 36;
                s.FrequencyLowMonths = 36; s.FrequencyMediumMonths = 24; s.FrequencyHighMonths = 12; s.FrequencyVeryHighMonths = 6; s.FrequencyExtremelyHighMonths = 3;
                adjust?.Invoke(s);
                app.Risk.UpdateMethodology(id, s, d.RowVersion);
                app.Risk.SubmitMethodology(id, app.Risk.GetMethodology(id).RowVersion);
            }
            using (var app = As(T.Partner))
                app.Risk.DecideMethodology(id, true, SyntheticBoardRef, DateTime.UtcNow.Date.AddDays(-1), null, app.Risk.GetMethodology(id).RowVersion);
            return id;
        }

        public Guid Item(string code, Guid? unit = null)
        {
            using (var app = As(T.Manager))
                return app.Risk.CreateUniverseItem(T.EntityId, new UniverseItemInput { Kind = unit != null ? UniverseItemKind.Branch : UniverseItemKind.Process, Code = code, Name = "Synthetic " + code, BusinessUnitId = unit });
        }

        /// <summary>Prepares and submits an assessment as <paramref name="preparer"/> with every factor scored <paramref name="score"/>.</summary>
        public Guid SubmittedAssessment(Guid itemId, int score, int design, int? operating, RiskTrend trend = RiskTrend.Stable, string preparer = null)
        {
            using (var app = As(preparer ?? T.Auditor))
            {
                var id = app.Risk.StartAssessment(itemId);
                Save(app, id, score, design, operating, trend);
                app.Risk.SubmitAssessment(id, app.Risk.GetAssessment(id).RowVersion);
                return id;
            }
        }

        public static void Save(ReguAuditApplication app, Guid assessmentId, int score, int design, int? operating, RiskTrend trend = RiskTrend.Stable)
        {
            var d = app.Risk.GetAssessment(assessmentId);
            var input = new AssessmentInput { AsOfDate = DateTime.UtcNow.Date, Trend = trend, DesignScore = design, OperatingScore = operating, Rationale = "Synthetic rationale." };
            foreach (var f in d.Scores) input.Scores[f.FactorId] = new FactorScoreInput { Score = score, Note = "Synthetic." };
            app.Risk.SaveAssessment(assessmentId, input, d.RowVersion);
        }

        public Guid ApprovedAssessment(Guid itemId, int score, int design, int? operating, RiskTrend trend = RiskTrend.Stable)
        {
            var id = SubmittedAssessment(itemId, score, design, operating, trend);
            using (var app = As(T.Manager)) app.Risk.DecideAssessment(id, true, null, app.Risk.GetAssessment(id).RowVersion);
            return id;
        }
    }
}
