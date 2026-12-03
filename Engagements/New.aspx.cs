using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application;
using Regtech.Code;

namespace Regtech.Engagements
{
    public partial class New : ReguAuditPage
    {
        private Guid OrganisationId { get { return QueryId("org"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;

            var entities = App.Organisations.ListEntities(OrganisationId).Where(x => x.IsActive); // enforces membership
            EntityList.Items.Clear();
            foreach (var entity in entities)
            {
                EntityList.Items.Add(new ListItem(entity.LegalName + " (" + Display.Name(entity.Category) + ")", entity.Id.ToString()));
            }
            DetailsForm.Initialise(App.Engagements.ListEngagements(OrganisationId), null);
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            Guid entityId;
            if (!Guid.TryParse(EntityList.SelectedValue, out entityId))
            {
                AddError("Select the audited entity. Add one under Entities and units first if the list is empty.");
                return;
            }

            Guid engagementId = Guid.Empty;
            if (Execute(() => engagementId = App.Engagements.CreateEngagement(new CreateEngagementRequest
                {
                    OrganisationId = OrganisationId,
                    RegulatedEntityId = entityId,
                    Reference = Reference.Text,
                    Title = DetailsForm.TitleValue,
                    AuditType = DetailsForm.AuditTypeValue,
                    PeriodStart = DetailsForm.PeriodStartValue,
                    PeriodEnd = DetailsForm.PeriodEndValue,
                    Objectives = DetailsForm.ObjectivesValue,
                    Scope = DetailsForm.ScopeValue,
                    PriorEngagementId = DetailsForm.PriorEngagementValue,
                    PriorAuditReference = DetailsForm.PriorAuditReferenceValue
                })))
            {
                RedirectWithStatus("/Engagements/Detail?id=" + engagementId, "created");
            }
        }
    }
}
