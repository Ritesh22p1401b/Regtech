using System;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Workpapers;
using Regtech.Code;
using Regtech.Domain.Workpapers;

namespace Regtech.Audit
{
    public partial class AuditorsPage : ReguAuditPage
    {
        private AuditorRegister _register;
        private Guid? _editId;

        protected Guid EntityId { get; private set; }
        protected bool CanEdit => _register != null && _register.CanEdit;

        protected static string RuleCss(object severity)
        {
            switch (severity is RuleSeverity s ? s : RuleSeverity.Info)
            {
                case RuleSeverity.Violation: return "badge text-bg-danger";
                case RuleSeverity.Warning: return "badge text-bg-warning";
                default: return "badge text-bg-light";
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            var entity = ParseOptionalGuid(Request.QueryString["entity"]);
            if (entity == null)
            {
                EntitiesGrid.DataSource = App.Workpapers.ListEntities();
                EntitiesGrid.DataBind();
                return;
            }
            EntityId = entity.Value;
            var asOf = FormFields.OptionalDate(Request.QueryString["asof"]);
            _register = App.Workpapers.GetAuditorRegister(EntityId, asOf); // members only; 404 otherwise
            _editId = ParseOptionalGuid(Request.QueryString["edit"]);
            var editing = _editId == null ? null : _register.Auditors.SingleOrDefault(a => a.Id == _editId);
            if (_editId != null && editing == null) throw new Regtech.Application.Common.AccessDeniedException();

            ChoosePanel.Visible = false;
            RegisterPanel.Visible = true;
            EntityText.Text = _register.EntityName;
            ApplicabilityText.Text = _register.RulesApply
                ? "Rules from " + _register.RulesSource + " (paras 14, 15 and 18) are checked for this commercial bank."
                : "These rules apply to commercial banks only (para 3). This entity is " + Display.Name(_register.Category) + ", so the rules are not evaluated.";
            ViolationsText.Text = _register.RulesApply ? _register.Violations + " violation(s) as of " + Display.Date(_register.AsOf) : "Not evaluated";
            PolicyText.Text = _register.Policy == null
                ? "No policy recorded. Until one is, no break in service ends continuous tenure (the strictest reading)."
                : "Reference " + _register.Policy.PolicyReference + ", approved " + Display.Date(_register.Policy.ApprovedOn) + "; a break of "
                  + _register.Policy.TenureBreakMonths + " month(s) or more ends continuous tenure. Recorded by " + _register.PolicyUpdatedBy + ".";
            PolicyPanel.Visible = _register.CanRecordPolicy;
            EditPanel.Visible = _register.CanEdit;
            AssignmentPanel.Visible = _register.Auditors.Count > 0;
            EmptyText.Text = _register.Auditors.Count == 0 ? "No auditors recorded yet." : null;

            if (!IsPostBack)
            {
                AsOfBox.Text = FormFields.DateText(_register.AsOf);
                AuditorsRepeater.DataSource = _register.Auditors;
                AuditorsRepeater.DataBind();
                PolicyRowVersionField.Value = RowVersionToString(_register.PolicyRowVersion);
                if (_register.Policy != null)
                {
                    PolicyReferenceBox.Text = _register.Policy.PolicyReference;
                    PolicyDateBox.Text = FormFields.DateText(_register.Policy.ApprovedOn);
                    BreakMonthsBox.Text = _register.Policy.TenureBreakMonths.ToString(CultureInfo.InvariantCulture);
                    PolicyNoteBox.Text = _register.Policy.Note;
                }
                BindEnum<AuditorKind>(KindList);
                HomeUnitList.Items.Add(new ListItem("No home unit", ""));
                AssignUnitList.Items.Add(new ListItem("Choose a branch or unit", ""));
                foreach (var u in _register.Units)
                {
                    HomeUnitList.Items.Add(new ListItem(u.Text, u.Id.ToString()));
                    AssignUnitList.Items.Add(new ListItem(u.Text, u.Id.ToString()));
                }
                foreach (var a in _register.Auditors) AssignAuditorList.Items.Add(new ListItem(a.Name, a.Id.ToString()));
                if (editing != null)
                {
                    AuditorFormHeading.Text = "Edit " + editing.Name;
                    SaveAuditorButton.Text = "Save auditor";
                    AuditorRowVersionField.Value = RowVersionToString(editing.RowVersion);
                    NameBox.Text = editing.Name;
                    KindList.SelectedValue = ((int)editing.Kind).ToString(CultureInfo.InvariantCulture);
                    BirthBox.Text = FormFields.DateText(editing.DateOfBirth);
                    var home = _register.Units.FirstOrDefault(u => u.Text == editing.HomeUnit);
                    HomeUnitList.SelectedValue = home == null ? "" : home.Id.ToString();
                    DirectorBox.Checked = editing.PartnerIsBankDirector;
                    AuditorNoteBox.Text = editing.Note;
                    ActiveBox.Checked = editing.IsActive;
                }
            }
        }

        private string Url => "/Audit/Auditors?entity=" + EntityId;

        protected void AsOf_Click(object sender, EventArgs e)
        {
            var date = FormFields.OptionalDate(AsOfBox.Text);
            Response.Redirect(Url + (date == null ? "" : "&asof=" + FormFields.DateText(date)), false);
            Context.ApplicationInstance.CompleteRequest();
        }

        protected void Policy_Click(object sender, EventArgs e)
        {
            var approved = FormFields.OptionalDate(PolicyDateBox.Text);
            var months = FormFields.OptionalInt(BreakMonthsBox.Text);
            if (approved == null) { AddError("Enter the date the policy was approved."); return; }
            if (months == null) { AddError("Enter the break, in months, that ends continuous tenure under the bank's policy."); return; }
            var input = new PolicyInput { PolicyReference = PolicyReferenceBox.Text, ApprovedOn = approved.Value, TenureBreakMonths = months.Value, Note = PolicyNoteBox.Text };
            if (Execute(() => App.Workpapers.RecordConcurrentAuditPolicy(EntityId, input, RowVersionFromString(PolicyRowVersionField.Value))))
                RedirectWithStatus(Url, "saved");
        }

        protected void SaveAuditor_Click(object sender, EventArgs e)
        {
            var input = new AuditorInput
            {
                Name = NameBox.Text, Kind = SelectedEnum<AuditorKind>(KindList), DateOfBirth = FormFields.OptionalDate(BirthBox.Text),
                HomeBusinessUnitId = ParseOptionalGuid(HomeUnitList.SelectedValue), PartnerIsBankDirector = DirectorBox.Checked,
                Note = AuditorNoteBox.Text, IsActive = ActiveBox.Checked
            };
            if (_editId != null)
            {
                if (Execute(() => App.Workpapers.UpdateAuditor(_editId.Value, input, RowVersionFromString(AuditorRowVersionField.Value)))) RedirectWithStatus(Url, "saved");
            }
            else if (Execute(() => App.Workpapers.AddAuditor(EntityId, input))) RedirectWithStatus(Url, "created");
        }

        protected void AddAssignment_Click(object sender, EventArgs e)
        {
            var auditor = ParseOptionalGuid(AssignAuditorList.SelectedValue);
            var unit = ParseOptionalGuid(AssignUnitList.SelectedValue);
            var start = FormFields.OptionalDate(StartBox.Text);
            var end = FormFields.OptionalDate(EndBox.Text);
            if (auditor == null || unit == null) { AddError("Choose the auditor and the branch or unit."); return; }
            if (start == null) { AddError("Enter the start date."); return; }
            if (!string.IsNullOrWhiteSpace(EndBox.Text) && end == null) { AddError("The end date is not valid."); return; }
            var input = new AssignmentInput { BusinessUnitId = unit.Value, StartDate = start.Value, EndDate = end, Note = AssignNoteBox.Text };
            if (Execute(() => App.Workpapers.AddAssignment(auditor.Value, input))) RedirectWithStatus(Url, "saved");
        }

        protected void Assignments_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            var parts = Convert.ToString(e.CommandArgument).Split('|');
            if (e.CommandName != "Remove" || parts.Length != 2 || !Guid.TryParse(parts[0], out var auditor) || !Guid.TryParse(parts[1], out var assignment)) return;
            if (Execute(() => App.Workpapers.RemoveAssignment(auditor, assignment))) RedirectWithStatus(Url, "saved");
        }
    }
}
