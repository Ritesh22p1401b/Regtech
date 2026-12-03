using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application;
using Regtech.Code;
using Regtech.Domain.Engagements;

namespace Regtech.Engagements
{
    /// <summary>
    /// Engagement workspace. Buttons are shown according to <see cref="EngagementDetail.CanEdit"/> and
    /// <see cref="EngagementDetail.AllowedTransitions"/>, which are advisory: every command is re-authorised by the service.
    /// </summary>
    public partial class Detail : ReguAuditPage
    {
        private Guid EngagementId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Engagements/Detail?id=" + EngagementId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var detail = App.Engagements.GetEngagement(EngagementId); // enforces access; 404 otherwise

            Title = detail.Reference + " - " + detail.Title;
            Heading.Text = detail.Reference + " - " + detail.Title;
            StatusLabel.Text = Display.Name(detail.Status);
            EntityLabel.Text = detail.EntityName + " (" + Display.Name(detail.EntityCategory) + ")";
            BackLink.NavigateUrl = "/Engagements/List?org=" + detail.OrganisationId;
            EvidenceLink.NavigateUrl = "/Evidence/?engagement=" + detail.Id;
            ProgrammeLink.NavigateUrl = "/Engagements/Programme?engagement=" + detail.Id;
            WorkpapersLink.NavigateUrl = "/Engagements/Workpapers?engagement=" + detail.Id;
            AnalyticsLink.NavigateUrl = "/Analytics/?engagement=" + detail.Id;
            FindingsLink.NavigateUrl = "/Findings/?engagement=" + detail.Id;
            AgentsLink.NavigateUrl ="/Agents/?engagement=" + detail.Id;

            var sources = App.Library.GetEngagementApplicability(EngagementId);
            SourcesCategory.Text = Display.Name(sources.EntityCategory);
            SourcesWarningPanel.Visible = sources.Warning != null;
            SourcesWarning.Text = sources.Warning;
            SourcesGrid.Visible = sources.Applicable.Count > 0;
            SourcesGrid.DataSource = sources.Applicable;
            SourcesGrid.DataBind();
            ExcludedPanel.Visible = sources.NotForThisCategory.Count > 0;
            ExcludedList.DataSource = sources.NotForThisCategory;
            ExcludedList.DataBind();

            TransitionPanel.Visible = detail.AllowedTransitions.Count > 0;
            NoTransitions.Visible = detail.AllowedTransitions.Count == 0;
            TeamGrid.Columns[2].Visible = detail.CanEdit;

            // Bound on GET only: rebinding on postback would detach the clicked button before its
            // command event bubbles. Every command redirects (PRG), so the page is rebuilt from the server.
            // Command arguments posted back are re-authorised by the service, never trusted.
            if (!IsPostBack)
            {
                PlanningGaps.DataSource = detail.PlanningGaps;
                PlanningGaps.DataBind();
                Transitions.DataSource = detail.AllowedTransitions;
                Transitions.DataBind();
                TeamGrid.DataSource = detail.Team;
                TeamGrid.DataBind();
                HistoryGrid.DataSource = App.Engagements.GetHistory(EngagementId);
                HistoryGrid.DataBind();

                RowVersionField.Value = RowVersionToString(detail.RowVersion);
                DetailsForm.Initialise(App.Engagements.ListEngagements(detail.OrganisationId), detail.Id);
                DetailsForm.Fill(detail);
                BindScope(detail);
                BindTeamChoices();
            }

            DetailsForm.ReadOnly = !detail.CanEdit;
            SaveDetailsButton.Visible = detail.CanEdit;
            ScopeUnits.Enabled = detail.CanEdit;
            SaveScopeButton.Visible = detail.CanEdit && ScopeUnits.Items.Count > 0;
            NoUnits.Visible = ScopeUnits.Items.Count == 0;
            AddTeamPanel.Visible = detail.CanEdit;
        }

        private void BindScope(EngagementDetail detail)
        {
            var inScope = new HashSet<Guid>(detail.ScopeUnits.Select(u => u.Id));
            ScopeUnits.Items.Clear();
            foreach (var unit in App.Organisations.ListUnits(detail.RegulatedEntityId).Where(u => u.IsActive || inScope.Contains(u.Id)))
            {
                ScopeUnits.Items.Add(new ListItem(" " + unit.Code + " - " + unit.Name + " (" + Display.Name(unit.UnitType) + ")", unit.Id.ToString())
                {
                    Selected = inScope.Contains(unit.Id)
                });
            }
        }

        private void BindTeamChoices()
        {
            Candidate.Items.Clear();
            foreach (var member in App.Engagements.ListTeamCandidates(EngagementId))
            {
                Candidate.Items.Add(new ListItem(member.DisplayName + " (" + Display.Roles(member.Roles) + ")", member.UserId));
            }
            BindEnum<EngagementRole>(TeamRole);
        }

        protected void SaveDetails_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Engagements.UpdateEngagement(new UpdateEngagementRequest
                {
                    EngagementId = EngagementId,
                    RowVersion = RowVersionFromString(RowVersionField.Value),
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
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void SaveScope_Click(object sender, EventArgs e)
        {
            var selected = new List<Guid>();
            foreach (ListItem item in ScopeUnits.Items)
            {
                Guid id;
                if (item.Selected && Guid.TryParse(item.Value, out id)) selected.Add(id);
            }
            if (Execute(() => App.Engagements.SetScope(EngagementId, selected))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void AddTeam_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(Candidate.SelectedValue))
            {
                AddError("Select a person to add.");
                return;
            }
            if (Execute(() => App.Engagements.AddTeamMember(EngagementId, Candidate.SelectedValue, SelectedEnum<EngagementRole>(TeamRole))))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void TeamGrid_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            Guid teamMemberId;
            if (e.CommandName != "RemoveMember" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out teamMemberId)) return;
            if (Execute(() => App.Engagements.RemoveTeamMember(EngagementId, teamMemberId))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Transitions_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            int target;
            if (e.CommandName != "Move" || !int.TryParse(Convert.ToString(e.CommandArgument), out target)) return;
            if (Execute(() => App.Engagements.ChangeStatus(EngagementId, (EngagementStatus)target,
                    RowVersionFromString(RowVersionField.Value), Reason.Text)))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }
    }
}
