using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Regtech.Application.Ai;
using Regtech.Application.Common;
using Regtech.Application.Engagements;
using Regtech.Application.Evidence;
using Regtech.Application.Library;
using Regtech.Domain.Agents;
using Regtech.Domain.Ai;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Agents
{
    /// <summary>
    /// Bounded agent orchestration over the AI gateway (ADR-0005). The model proposes one JSON action per turn; the
    /// server validates it, runs permitted tools as the signed-in initiator, and turns every write into a proposal
    /// that a human must approve. Each step is persisted before the next model call.
    /// </summary>
    public sealed partial class AgentService : ServiceBase
    {
        private readonly AiGatewayService _ai;
        private readonly EvidenceService _evidence;
        private readonly RegulatoryLibraryService _library;
        private readonly EngagementService _engagements;
        private readonly Regtech.Application.Risk.RiskService _risk;
        private readonly Regtech.Application.Workpapers.WorkpaperService _workpapers;
        private readonly Regtech.Application.Analytics.AnalyticsService _analytics;
        private readonly Regtech.Application.Findings.FindingService _findings;

        internal AgentService(ReguAuditDbContext db, AccessControl access, AiGatewayService ai, EvidenceService evidence,
            RegulatoryLibraryService library, EngagementService engagements, Regtech.Application.Risk.RiskService risk,
            Regtech.Application.Workpapers.WorkpaperService workpapers, Regtech.Application.Analytics.AnalyticsService analytics,
            Regtech.Application.Findings.FindingService findings)
            : base(db, access)
        {
            _risk = risk;
            _workpapers = workpapers;
            _analytics = analytics;
            _findings = findings;
            _ai = ai;
            _evidence = evidence;
            _library = library;
            _engagements = engagements;
        }

        /// <summary>Seconds one request may spend advancing a run before it pauses (tests shorten it).</summary>
        internal int SliceSeconds { get; set; } = AgentCatalogue.SliceSeconds;

        public static IReadOnlyList<AgentCatalogueItem> Catalogue => AgentCatalogue.Agents.Select(a => new AgentCatalogueItem
        {
            Kind = a.Kind,
            Key = a.Key,
            Name = a.Name,
            Mission = a.Mission,
            Limitation = a.Limitation,
            PromptVersion = a.PromptVersion,
            Tools = a.Tools.Select(AgentCatalogue.Tool).Select(t => new AgentToolView
            {
                Name = t.Name, Description = t.Description, IsWrite = t.IsWrite, IsAvailable = t.IsAvailable, AvailableFromPhase = t.AvailableFromPhase
            }).ToList()
        }).ToList();

        // ================================================================ access

        /// <summary>Team members other than read-only members (and partners) may run agents on an active engagement.</summary>
        private static bool MayRunAgents(EngagementAccess access) => access.CanUploadAsTeam;

        private static bool MayDecide(EngagementAccess access, AgentApprovalKind kind) =>
            kind == AgentApprovalKind.Decision
                ? access.CanEdit || (access.IsReviewer && access.IsActive)
                : access.CanEdit;

        private AgentRun LoadRun(Guid runId, string operation, bool tracking, out EngagementAccess access)
        {
            var query = tracking ? Db.AgentRuns : Db.AgentRuns.AsNoTracking();
            var run = query.SingleOrDefault(r => r.Id == runId);
            if (run == null) throw Access.Deny(null, "AgentRun", runId, operation + ": not found");
            access = Access.EngagementAccessFor(run.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(run.OrganisationId, "AgentRun", runId, operation + ": not on team");
            return run;
        }

        // ================================================================ queries

        public AgentWorkspace GetWorkspace(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "GetAgentWorkspace");
            var engagement = access.Engagement;
            var runs = RunSummaries(Db.AgentRuns.AsNoTracking().Where(r => r.EngagementId == engagementId && r.ParentRunId == null)
                .OrderByDescending(r => r.StartedUtc).Take(100).ToList());
            var pending = Db.AgentApprovals.AsNoTracking()
                .Where(a => a.EngagementId == engagementId && a.Status == AgentApprovalStatus.Pending)
                .OrderBy(a => a.CreatedUtc).ToList();

            string reason = null;
            if (!access.IsActive) reason = "The engagement is closed or cancelled.";
            else if (!MayRunAgents(access)) reason = "Read-only team members cannot run agents.";
            var profiles = AgentProfiles();
            if (reason == null && profiles.Count == 0)
            {
                reason = "No model profile is ready for agents. A platform administrator must enable a chat profile with structured output that allows Confidential data.";
            }

            return new AgentWorkspace
            {
                EngagementId = engagement.Id,
                OrganisationId = engagement.OrganisationId,
                EngagementReference = engagement.Reference,
                EngagementTitle = engagement.Title,
                CanStart = reason == null,
                CannotStartReason = reason,
                Agents = Catalogue,
                Profiles = profiles,
                Runs = runs,
                PendingApprovals = ApprovalViews(pending, access)
            };
        }

        public AgentRunDetail GetRun(Guid runId)
        {
            var run = LoadRun(runId, "GetAgentRun", false, out var access);
            var steps = Db.AgentSteps.AsNoTracking().Where(s => s.RunId == runId).OrderBy(s => s.Sequence).ToList();
            var approvals = Db.AgentApprovals.AsNoTracking().Where(a => a.RunId == runId).OrderBy(a => a.CreatedUtc).ToList();
            var citations = Db.AgentCitations.AsNoTracking().Where(c => c.RunId == runId).ToList();
            var children = RunSummaries(Db.AgentRuns.AsNoTracking().Where(r => r.ParentRunId == runId).OrderBy(r => r.StartedUtc).ToList());
            var profile = Db.AiModelProfiles.AsNoTracking().Where(p => p.Id == run.ProfileId).Select(p => p.Name).FirstOrDefault();
            var userId = Access.CurrentUserId;
            var topLevel = run.ParentRunId == null;

            return new AgentRunDetail
            {
                Id = run.Id,
                EngagementId = run.EngagementId,
                EngagementReference = access.Engagement.Reference,
                ParentRunId = run.ParentRunId,
                Agent = run.Agent,
                AgentName = AgentCatalogue.Agent(run.Agent).Name,
                Task = run.Task,
                Status = run.Status,
                StatusReason = run.StatusReason,
                InitiatedByName = Names(new[] { run.InitiatedByUserId }).Values.FirstOrDefault(),
                StartedUtc = run.StartedUtc,
                CompletedUtc = run.CompletedUtc,
                ProfileName = profile,
                ProviderKind = (AiProviderKind)run.ProviderKind,
                ModelId = run.ModelId,
                PromptVersion = run.PromptVersion,
                PromptSha256 = run.PromptSha256,
                StepCount = run.StepCount,
                StepBudget = run.StepBudget,
                HighestClassification = (AiDataClassifications)run.HighestClassification,
                FinalSummary = run.FinalSummary,
                RejectedCitationCount = run.RejectedCitationCount,
                InjectionSuspected = run.InjectionSuspected,
                CanContinue = topLevel && run.InitiatedByUserId == userId && MayRunAgents(access) && IsResumable(run),
                CanCancel = topLevel && !AgentCatalogue.IsTerminal(run.Status) && (run.InitiatedByUserId == userId || access.CanEdit),
                RowVersion = run.RowVersion,
                Steps = steps.Select(s => new AgentStepView
                {
                    Sequence = s.Sequence, Kind = s.Kind, ToolName = s.ToolName, Outcome = s.Outcome, Reason = s.Reason,
                    ArgumentsJson = s.ArgumentsJson, ResultText = s.ResultText, InjectionSuspected = s.InjectionSuspected,
                    ExecutionLogId = s.ExecutionLogId, ChildRunId = s.ChildRunId, ApprovalId = s.ApprovalId, CreatedUtc = s.CreatedUtc
                }).ToList(),
                Citations = citations.OrderBy(c => c.CitationText).Select(c => new AgentCitationView { ClauseId = c.ClauseId, CitationText = c.CitationText }).ToList(),
                Approvals = ApprovalViews(approvals, access),
                Children = children
            };
        }

        /// <summary>Enabled chat profiles with structured output that may receive Confidential data (what agent runs need).</summary>
        private List<AgentProfileOption> AgentProfiles()
        {
            var chat = AiProfilePurpose.Chat;
            var profiles = Db.AiModelProfiles.AsNoTracking().Where(p => p.Purpose == chat && p.Enabled).ToList();
            var connections = Db.AiProviderConnections.AsNoTracking().ToDictionary(c => c.Id);
            return profiles
                .Where(p => p.Capabilities.HasFlag(AiCapabilities.StructuredOutput) && p.AllowedClassifications.HasFlag(AiDataClassifications.Confidential)
                            && connections.ContainsKey(p.ConnectionId) && connections[p.ConnectionId].Enabled)
                .OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name)
                .Select(p => new AgentProfileOption
                {
                    Id = p.Id, Name = p.Name, ProviderKind = connections[p.ConnectionId].Kind, ModelId = p.ModelId, IsDefault = p.IsDefault,
                    AllowsRestricted = p.AllowedClassifications.HasFlag(AiDataClassifications.Restricted)
                }).ToList();
        }

        private List<AgentRunSummary> RunSummaries(List<AgentRun> runs)
        {
            var ids = runs.Select(r => r.Id).ToList();
            var pending = Db.AgentApprovals.AsNoTracking().Where(a => ids.Contains(a.RunId) && a.Status == AgentApprovalStatus.Pending)
                .GroupBy(a => a.RunId).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var names = Names(runs.Select(r => r.InitiatedByUserId));
            return runs.Select(r => new AgentRunSummary
            {
                Id = r.Id,
                ParentRunId = r.ParentRunId,
                Agent = r.Agent,
                AgentName = AgentCatalogue.Agent(r.Agent).Name,
                TaskExcerpt = r.Task.Length <= 140 ? r.Task : r.Task.Substring(0, 137) + "...",
                Status = r.Status,
                StatusReason = r.StatusReason,
                StartedUtc = r.StartedUtc,
                CompletedUtc = r.CompletedUtc,
                InitiatedByName = names.TryGetValue(r.InitiatedByUserId, out var n) ? n : null,
                StepCount = r.StepCount,
                StepBudget = r.StepBudget,
                PendingApprovals = pending.TryGetValue(r.Id, out var p) ? p : 0,
                InjectionSuspected = r.InjectionSuspected
            }).ToList();
        }

        private List<AgentApprovalView> ApprovalViews(List<AgentApproval> approvals, EngagementAccess access)
        {
            var names = Names(approvals.Where(a => a.DecidedByUserId != null).Select(a => a.DecidedByUserId));
            var runIds = approvals.Select(a => a.RunId).Distinct().ToList();
            var agents = Db.AgentRuns.AsNoTracking().Where(r => runIds.Contains(r.Id)).Select(r => new { r.Id, r.Agent }).ToList().ToDictionary(r => r.Id, r => r.Agent);
            return approvals.Select(a => new AgentApprovalView
            {
                Id = a.Id,
                RunId = a.RunId,
                AgentName = agents.TryGetValue(a.RunId, out var k) ? AgentCatalogue.Agent(k).Name : null,
                Kind = a.Kind,
                Status = a.Status,
                Summary = a.Summary,
                PayloadJson = a.PayloadJson,
                InjectionSuspected = a.InjectionSuspected,
                CreatedUtc = a.CreatedUtc,
                DecidedByName = a.DecidedByUserId != null && names.TryGetValue(a.DecidedByUserId, out var n) ? n : null,
                DecidedUtc = a.DecidedUtc,
                DecisionNote = a.DecisionNote,
                CreatedEntityId = a.CreatedEntityId,
                RetainedNote = a.Status == AgentApprovalStatus.Approved && a.Kind == AgentApprovalKind.Finding && a.CreatedEntityId == null
                    ? "Approved before the findings module existed; the engagement lead or a partner can turn it into an AI-suggested finding on the Findings page."
                    : null,
                CanDecide = a.Status == AgentApprovalStatus.Pending && MayDecide(access, a.Kind),
                RowVersion = a.RowVersion
            }).ToList();
        }

        private Dictionary<string, string> Names(IEnumerable<string> userIds)
        {
            var ids = userIds.Where(u => u != null).Distinct().ToList();
            return Db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
        }

        private static bool IsResumable(AgentRun run) =>
            run.Status == AgentRunStatus.Ready ||
            (run.Status == AgentRunStatus.Running && run.RunningSinceUtc.HasValue &&
             run.RunningSinceUtc.Value < DateTime.UtcNow.AddMinutes(-AgentCatalogue.StaleRunningMinutes));

        // ================================================================ start, continue, cancel

        public async Task<Guid> StartRunAsync(StartAgentRunInput input, CancellationToken cancellationToken = default)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var access = Access.LoadEngagement(input.EngagementId, "StartAgentRun");
            if (!access.IsActive || !MayRunAgents(access))
            {
                throw Access.Deny(access.Engagement.OrganisationId, "Engagement", input.EngagementId, "StartAgentRun: requires a non-read-only team member on an active engagement");
            }
            var task = Validation.Clean(input.Task);
            new Validation()
                .Defined(input.Agent, "Agent")
                .Required(task, "Task", AgentRun.TaskMaxLength)
                .Check(task == null || task.Length >= 5, "Describe the task in at least 5 characters.")
                .ThrowIfInvalid();

            var profile = ResolveAgentProfile(input.ProfileId);
            var connection = Db.AiProviderConnections.AsNoTracking().Single(c => c.Id == profile.ConnectionId);
            var definition = AgentCatalogue.Agent(input.Agent);
            var tools = AgentCatalogue.ToolsFor(definition.Kind, isChildRun: false);
            var budget = AgentCatalogue.BudgetFor(definition.Kind);
            var prompt = AgentPrompts.SystemPrompt(definition, tools, budget);

            var run = new AgentRun
            {
                Id = Guid.NewGuid(),
                OrganisationId = access.Engagement.OrganisationId,
                EngagementId = input.EngagementId,
                Agent = definition.Kind,
                Task = task,
                Status = AgentRunStatus.Ready,
                InitiatedByUserId = Access.CurrentUserId,
                StartedUtc = DateTime.UtcNow,
                ProfileId = profile.Id,
                ConnectionId = connection.Id,
                ProviderKind = (int)connection.Kind,
                ModelId = profile.ModelId,
                PromptVersion = definition.PromptVersion,
                PromptSha256 = AgentPrompts.Sha256(prompt),
                StepBudget = budget,
                HighestClassification = (int)AiDataClassifications.Confidential
            };
            InTransaction(() =>
            {
                Db.AgentRuns.Add(run);
                Db.SaveChanges();
                Audit(AuditActions.AgentRunStarted, run.OrganisationId, "AgentRun", run.Id,
                    "Engagement=" + access.Engagement.Reference + "; Agent=" + definition.Key + "; Prompt=" + run.PromptVersion +
                    "; Profile=" + profile.Name + "; Provider=" + connection.Kind + "; Model=" + profile.ModelId);
            });

            await AdvanceAsync(run.Id, cancellationToken);
            return run.Id;
        }

        private AiModelProfile ResolveAgentProfile(Guid? profileId)
        {
            var chat = AiProfilePurpose.Chat;
            var profile = profileId.HasValue
                ? Db.AiModelProfiles.AsNoTracking().SingleOrDefault(p => p.Id == profileId.Value)
                : Db.AiModelProfiles.AsNoTracking().SingleOrDefault(p => p.Purpose == chat && p.IsDefault);
            if (profile == null) throw new ValidationFailedException(profileId.HasValue ? "The model profile was not found." : "No default chat profile is configured.");
            var option = AgentProfiles().FirstOrDefault(p => p.Id == profile.Id);
            if (option == null)
            {
                throw new ValidationFailedException("The model profile '" + profile.Name + "' cannot run agents: it must be an enabled chat profile on an enabled connection, " +
                    "with Structured output enabled and Confidential data allowed.");
            }
            return profile;
        }

        /// <summary>Continues a run that is Ready (or interrupted). Only the initiator may continue, so tools always run with their permissions.</summary>
        public async Task AdvanceAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            var run = LoadRun(runId, "AdvanceAgentRun", true, out var access);
            if (run.ParentRunId != null || run.InitiatedByUserId != Access.CurrentUserId || !MayRunAgents(access))
            {
                throw Access.Deny(run.OrganisationId, "AgentRun", runId, "AdvanceAgentRun: only the initiator (still on the team) may continue a run");
            }
            if (!IsResumable(run))
            {
                throw new ValidationFailedException(run.Status == AgentRunStatus.AwaitingApproval
                    ? "The run is waiting for a human decision."
                    : run.Status == AgentRunStatus.Running ? "The run is already in progress." : "The run has finished.");
            }

            run.Status = AgentRunStatus.Running;
            run.RunningSinceUtc = DateTime.UtcNow;
            run.StatusReason = null;
            InTransaction(() => Db.SaveChanges());   // claims the run (row version): a concurrent continue fails here

            using (var slice = new CancellationTokenSource(TimeSpan.FromSeconds(SliceSeconds)))
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, slice.Token))
            {
                try
                {
                    await RunLoopAsync(run, access, slice, linked.Token);
                }
                catch (AccessDeniedException)
                {
                    TryFinish(run, "Access was lost during the run.");
                    throw;
                }
                catch (ConcurrencyConflictException)
                {
                    throw;   // cancelled (or changed) by someone else while this request was advancing it
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    if (!AgentCatalogue.IsTerminal(run.Status)) TryFinish(run, "Unexpected error (" + ex.GetType().Name + ").");
                    throw;
                }
            }
        }

        public void CancelRun(Guid runId, string reason)
        {
            var run = LoadRun(runId, "CancelAgentRun", true, out var access);
            if (run.ParentRunId != null || !(run.InitiatedByUserId == Access.CurrentUserId || access.CanEdit))
            {
                throw Access.Deny(run.OrganisationId, "AgentRun", runId, "CancelAgentRun: requires the initiator, engagement lead or partner");
            }
            if (AgentCatalogue.IsTerminal(run.Status)) throw new ValidationFailedException("The run has already finished.");
            var note = Validation.Clean(reason);
            new Validation().Optional(note, "Reason", AgentRun.ReasonMaxLength).ThrowIfInvalid();

            InTransaction(() =>
            {
                var now = DateTime.UtcNow;
                var runIds = Db.AgentRuns.Where(r => r.ParentRunId == runId).Select(r => r.Id).ToList();
                runIds.Add(runId);
                foreach (var child in Db.AgentRuns.Where(r => r.ParentRunId == runId).ToList().Where(c => !AgentCatalogue.IsTerminal(c.Status)))
                {
                    child.Status = AgentRunStatus.Cancelled;
                    child.CompletedUtc = now;
                    child.StatusReason = "Parent run cancelled.";
                }
                var withdrawn = 0;
                foreach (var approval in Db.AgentApprovals.Where(a => runIds.Contains(a.RunId) && a.Status == AgentApprovalStatus.Pending).ToList())
                {
                    approval.Status = AgentApprovalStatus.Withdrawn;
                    approval.DecidedUtc = now;
                    approval.DecisionNote = "Withdrawn: run cancelled.";
                    withdrawn++;
                }
                run.Status = AgentRunStatus.Cancelled;
                run.CompletedUtc = now;
                run.RunningSinceUtc = null;
                run.StatusReason = AgentAction.Cap("Cancelled" + (note != null ? ": " + note : "."), AgentRun.ReasonMaxLength);
                Db.SaveChanges();
                Audit(AuditActions.AgentRunCancelled, run.OrganisationId, "AgentRun", run.Id, "Agent=" + AgentCatalogue.Agent(run.Agent).Key + "; ApprovalsWithdrawn=" + withdrawn);
            });
        }

        // ================================================================ the loop

        private sealed class RunState
        {
            public List<AgentStep> Steps;
            public HashSet<string> Surfaced;
        }

        private RunState LoadState(Guid runId)
        {
            var steps = Db.AgentSteps.Where(s => s.RunId == runId).OrderBy(s => s.Sequence).ToList();
            return new RunState { Steps = steps, Surfaced = new HashSet<string>(steps.SelectMany(s => SurfacedSet.Parse(s.SurfacedReferences)), StringComparer.Ordinal) };
        }

        private async Task RunLoopAsync(AgentRun run, EngagementAccess access, CancellationTokenSource slice, CancellationToken token)
        {
            var definition = AgentCatalogue.Agent(run.Agent);
            var isChild = run.ParentRunId != null;
            var tools = AgentCatalogue.ToolsFor(run.Agent, isChild);
            var systemPrompt = AgentPrompts.SystemPrompt(definition, tools, run.StepBudget);
            var state = LoadState(run.Id);

            while (true)
            {
                if (run.StepCount >= run.StepBudget)
                {
                    Finish(run, AgentRunStatus.Failed, "Step budget of " + run.StepBudget + " reached without a final answer.");
                    return;
                }
                if (slice.IsCancellationRequested)
                {
                    if (isChild) Finish(run, AgentRunStatus.Failed, "Time slice ended before the delegated task finished.");
                    else Pause(run, AgentRunStatus.Ready, "Paused after " + SliceSeconds + " seconds. Continue the run to resume.");
                    return;
                }

                AiChatResult reply;
                run.StepCount++;
                try
                {
                    reply = await _ai.CompleteAsync(new AiChatRequest
                    {
                        ProfileId = run.ProfileId,
                        Purpose = "Agent." + definition.Key,
                        Classification = (AiDataClassifications)run.HighestClassification,
                        EngagementId = run.EngagementId,
                        Messages = Conversation(run, systemPrompt, state.Steps),
                        JsonSchema = AgentPrompts.ActionSchema
                    }, token);
                }
                catch (OperationCanceledException) when (slice.IsCancellationRequested)
                {
                    // The gateway logs the call as Cancelled and rethrows the cancellation itself.
                    run.StepCount--;   // the interrupted turn is retried on continue
                    if (isChild) Finish(run, AgentRunStatus.Failed, "Time slice ended before the delegated task finished.");
                    else Pause(run, AgentRunStatus.Ready, "Paused after " + SliceSeconds + " seconds. Continue the run to resume.");
                    return;
                }
                catch (AiGatewayFailure failure)
                {
                    AddStep(run, state, new AgentStep { Kind = AgentStepKind.ModelFailure, Outcome = AgentStepOutcome.Error, ExecutionLogId = failure.LogId, ResultText = AgentAction.Cap(failure.Message, 1000) });
                    Finish(run, AgentRunStatus.Failed, AgentAction.Cap("Model call " + failure.Status.ToString().ToLowerInvariant() + ": " + failure.Message, AgentRun.ReasonMaxLength));
                    return;
                }
                run.ModelId = AgentAction.Cap(reply.ModelId ?? run.ModelId, AgentRun.ModelIdMaxLength);

                var action = AgentAction.Parse(reply.Text, out var parseError);
                var output = AgentAction.Cap(reply.Text, AgentStep.ModelOutputMaxLength);
                if (action == null)
                {
                    AddStep(run, state, new AgentStep
                    {
                        Kind = AgentStepKind.InvalidReply, Outcome = AgentStepOutcome.Refused, ModelOutput = output, ExecutionLogId = reply.LogId,
                        ResultText = "ReguAudit: your reply was refused. " + parseError + " Reply with exactly one JSON object as specified."
                    });
                    var trailing = state.Steps.AsEnumerable().Reverse().TakeWhile(s => s.Kind == AgentStepKind.InvalidReply).Count();
                    if (trailing >= AgentCatalogue.MaxConsecutiveInvalidReplies)
                    {
                        Finish(run, AgentRunStatus.Failed, "The model returned " + trailing + " invalid replies in a row.");
                        return;
                    }
                    continue;
                }

                if (action.IsFinal)
                {
                    Complete(run, state, action, output, reply.LogId);
                    return;
                }

                var outcome = await ExecuteToolAsync(run, access, state, tools, action, slice, token);
                var step = new AgentStep
                {
                    Kind = AgentStepKind.ToolCall,
                    ToolName = AgentAction.Cap(action.ToolName, AgentStep.ToolNameMaxLength),
                    ModelOutput = output,
                    ArgumentsJson = action.ArgumentsJson,
                    Reason = action.Reason,
                    Outcome = outcome.Outcome,
                    ResultText = UntrustedContent.Wrap(action.ToolName, outcome.Body, outcome.InjectionSuspected, AgentStep.ResultMaxLength),
                    SurfacedReferences = SurfacedSet.Format(outcome.Surfaced),
                    ExecutionLogId = reply.LogId,
                    ChildRunId = outcome.ChildRunId,
                    InjectionSuspected = outcome.InjectionSuspected
                };
                if (outcome.InjectionSuspected) run.InjectionSuspected = true;
                if (outcome.Classification > run.HighestClassification) run.HighestClassification = outcome.Classification;
                if (outcome.ChildSteps > 0) run.StepCount = Math.Min(run.StepBudget, run.StepCount + outcome.ChildSteps);

                if (outcome.Approval != null)
                {
                    RecordProposal(run, state, step, outcome.Approval);
                    if (outcome.Approval.Kind == AgentApprovalKind.Decision)
                    {
                        Pause(run, AgentRunStatus.AwaitingApproval, "Waiting for a human answer.");
                        return;
                    }
                }
                else
                {
                    AddStep(run, state, step);
                }
            }
        }

        private static List<AiMessage> Conversation(AgentRun run, string systemPrompt, List<AgentStep> steps)
        {
            var messages = new List<AiMessage>
            {
                new AiMessage(AiMessageRole.System, systemPrompt),
                new AiMessage(AiMessageRole.User, "Task from the audit team:\n" + run.Task)
            };
            foreach (var step in steps)
            {
                if (step.Kind == AgentStepKind.Decision)
                {
                    // A human answer follows the paused tool result: one user turn, so roles keep alternating.
                    var last = messages[messages.Count - 1];
                    messages[messages.Count - 1] = new AiMessage(AiMessageRole.User, last.Text + "\n" + step.ResultText);
                    continue;
                }
                if (step.ModelOutput != null) messages.Add(new AiMessage(AiMessageRole.Assistant, step.ModelOutput));
                if (step.ResultText != null) messages.Add(new AiMessage(AiMessageRole.User, step.ResultText));
            }
            return messages;
        }

        private void AddStep(AgentRun run, RunState state, AgentStep step)
        {
            step.Id = Guid.NewGuid();
            step.RunId = run.Id;
            step.Sequence = state.Steps.Count == 0 ? 1 : state.Steps[state.Steps.Count - 1].Sequence + 1;
            step.CreatedUtc = DateTime.UtcNow;
            InTransaction(() =>
            {
                Db.AgentSteps.Add(step);
                Db.SaveChanges();
            });
            state.Steps.Add(step);
            foreach (var key in SurfacedSet.Parse(step.SurfacedReferences)) state.Surfaced.Add(key);
        }

        private void RecordProposal(AgentRun run, RunState state, AgentStep step, ProposedApproval proposal)
        {
            var approval = new AgentApproval
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                OrganisationId = run.OrganisationId,
                EngagementId = run.EngagementId,
                Kind = proposal.Kind,
                Status = AgentApprovalStatus.Pending,
                PayloadJson = proposal.PayloadJson,
                Summary = AgentAction.Cap(proposal.Summary, AgentApproval.QuestionMaxLength),
                InjectionSuspected = run.InjectionSuspected,
                CreatedUtc = DateTime.UtcNow
            };
            step.ApprovalId = approval.Id;
            step.Outcome = proposal.Kind == AgentApprovalKind.Decision ? AgentStepOutcome.Paused : AgentStepOutcome.ProposalCreated;
            step.ResultText = UntrustedContent.Wrap(step.ToolName,
                proposal.Kind == AgentApprovalKind.Decision
                    ? "Question " + approval.Id + " recorded. The run now waits for a human answer."
                    : "Proposal " + approval.Id + " recorded as pending human approval. Nothing has been created; a human decides.",
                false, AgentStep.ResultMaxLength);
            step.Id = Guid.NewGuid();
            step.RunId = run.Id;
            step.Sequence = state.Steps.Count == 0 ? 1 : state.Steps[state.Steps.Count - 1].Sequence + 1;
            step.CreatedUtc = DateTime.UtcNow;
            approval.StepId = step.Id;

            InTransaction(() =>
            {
                Db.AgentSteps.Add(step);
                Db.SaveChanges();   // the step first: the approval references it
                Db.AgentApprovals.Add(approval);
                Db.SaveChanges();
                Audit(AuditActions.AgentApprovalRequested, run.OrganisationId, "AgentApproval", approval.Id,
                    "Run=" + run.Id + "; Kind=" + approval.Kind + "; InjectionSuspected=" + approval.InjectionSuspected);
            });
            state.Steps.Add(step);
        }

        private void Complete(AgentRun run, RunState state, AgentAction action, string output, Guid logId)
        {
            var allowed = new HashSet<Guid>(SurfacedSet.Ids(state.Surfaced, SurfacedSet.Clause));
            var requested = new List<Guid>();
            var rejected = 0;
            foreach (var c in action.Citations)
            {
                if (Guid.TryParse(c, out var id) && allowed.Contains(id)) requested.Add(id);
                else rejected++;
            }
            requested = requested.Distinct().ToList();
            var valid = _library.ValidCitations(requested);
            rejected += requested.Count - valid.Count;

            var step = new AgentStep
            {
                Kind = AgentStepKind.Final, Outcome = AgentStepOutcome.Executed, ModelOutput = output, Reason = action.Reason, ExecutionLogId = logId,
                ResultText = rejected > 0 ? "ReguAudit: " + rejected + " citation(s) were removed because they were not clause ids returned by search_approved_clauses in this run, or are no longer verified." : null
            };
            AddStep(run, state, step);

            InTransaction(() =>
            {
                foreach (var pair in valid)
                {
                    Db.AgentCitations.Add(new AgentCitation { RunId = run.Id, ClauseId = pair.Key, CitationText = AgentAction.Cap(pair.Value, AgentCitation.CitationMaxLength) });
                }
                run.FinalSummary = AgentAction.Cap(UntrustedContent.Neutralise(action.Summary), AgentRun.FinalSummaryMaxLength);
                run.RejectedCitationCount = rejected;
                SetTerminal(run, AgentRunStatus.Completed, rejected > 0 ? rejected + " citation(s) removed." : null);
                Db.SaveChanges();
                Audit(AuditActions.AgentRunCompleted, run.OrganisationId, "AgentRun", run.Id,
                    "Agent=" + AgentCatalogue.Agent(run.Agent).Key + "; Steps=" + run.StepCount + "; Citations=" + valid.Count + "; RejectedCitations=" + rejected +
                    "; InjectionSuspected=" + run.InjectionSuspected);
            });
        }

        private void Pause(AgentRun run, AgentRunStatus status, string reason)
        {
            run.Status = status;
            run.RunningSinceUtc = null;
            run.StatusReason = reason;
            InTransaction(() => Db.SaveChanges());
        }

        private void Finish(AgentRun run, AgentRunStatus status, string reason)
        {
            InTransaction(() =>
            {
                SetTerminal(run, status, reason);
                Db.SaveChanges();
                if (status == AgentRunStatus.Failed)
                {
                    Audit(AuditActions.AgentRunFailed, run.OrganisationId, "AgentRun", run.Id,
                        "Agent=" + AgentCatalogue.Agent(run.Agent).Key + "; Steps=" + run.StepCount + "; Reason=" + reason);
                }
            });
        }

        private void TryFinish(AgentRun run, string reason)
        {
            try
            {
                Finish(run, AgentRunStatus.Failed, reason);
            }
            catch (ConcurrencyConflictException)
            {
                // Someone else changed the run (for example cancelled it); their state stands.
            }
        }

        private static void SetTerminal(AgentRun run, AgentRunStatus status, string reason)
        {
            run.Status = status;
            run.CompletedUtc = DateTime.UtcNow;
            run.RunningSinceUtc = null;
            run.StatusReason = AgentAction.Cap(reason, AgentRun.ReasonMaxLength);
        }

        // ================================================================ approvals

        /// <summary>
        /// Approves or rejects a pending proposal. Approving runs the action as the approver, in the same transaction as
        /// the decision: an evidence request is created in Not requested (draft) status; a programme, an AI-suggested finding,
        /// a workpaper or report-summary AI draft, or an Open remediation action is created for humans to complete. Answers to
        /// questions resume the run.
        /// </summary>
        public void DecideApproval(Guid approvalId, bool approve, string note, byte[] rowVersion)
        {
            var approval = Db.AgentApprovals.SingleOrDefault(a => a.Id == approvalId);
            if (approval == null) throw Access.Deny(null, "AgentApproval", approvalId, "DecideAgentApproval: not found");
            var access = Access.EngagementAccessFor(approval.EngagementId);
            if (access == null || !access.CanView || !MayDecide(access, approval.Kind))
            {
                throw Access.Deny(approval.OrganisationId, "AgentApproval", approvalId, "DecideAgentApproval: requires engagement lead or partner" +
                    (approval.Kind == AgentApprovalKind.Decision ? " (or reviewer)" : "") + " on an open engagement");
            }
            if (approval.Status != AgentApprovalStatus.Pending) throw new ValidationFailedException("This proposal has already been decided.");
            var text = Validation.Clean(note);
            new Validation()
                .Optional(text, "Note", AgentApproval.NoteMaxLength)
                .Check(approve || text != null, "Give a reason for rejecting.")
                .ThrowIfInvalid();
            if (rowVersion != null) Db.Entry(approval).Property(a => a.RowVersion).OriginalValue = rowVersion;

            InTransaction(() =>
            {
                if (approve && approval.Kind == AgentApprovalKind.EvidenceRequest)
                {
                    approval.CreatedEntityId = _evidence.CreateRequest(approval.EngagementId, EvidenceInputFrom(approval.PayloadJson));
                }
                if (approve && approval.Kind == AgentApprovalKind.AuditProgramme)
                {
                    // A draft programme prepared by the run's initiator; it still needs its own approval by someone else.
                    var initiator = Db.AgentRuns.AsNoTracking().Where(r => r.Id == approval.RunId).Select(r => r.InitiatedByUserId).Single();
                    var p = ProgrammeFrom(approval.PayloadJson);
                    approval.CreatedEntityId = _risk.CreateProgrammeFromAgent(approval.EngagementId, p.Title, p.Objectives, p.Steps, approval.Id, initiator);
                }
                if (approve && approval.Kind == AgentApprovalKind.WorkpaperNarrative)
                {
                    // Stored as the AI draft on the workpaper (re-checked here); an auditor must adopt it before it counts.
                    var n = NarrativeFrom(approval.PayloadJson);
                    _workpapers.StoreAiDraft(approval.EngagementId, n.WorkpaperId, n.Narrative, approval.Id);
                    approval.CreatedEntityId = n.WorkpaperId;
                }
                if (approve && approval.Kind == AgentApprovalKind.Finding)
                {
                    // An AI-suggested draft finding prepared by the run's initiator. It must be confirmed against the evidence
                    // before submission, and approved by someone who neither prepared nor confirmed it.
                    var initiator = Db.AgentRuns.AsNoTracking().Where(r => r.Id == approval.RunId).Select(r => r.InitiatedByUserId).Single();
                    approval.CreatedEntityId = _findings.CreateFromAiApproval(approval, initiator);
                }
                if (approve && approval.Kind == AgentApprovalKind.ReportSummary)
                {
                    // Kept as the draft report's AI summary; a human adopts (and may edit) it before it counts.
                    approval.CreatedEntityId = _findings.StoreAiReportSummary(approval.EngagementId, ReportSummaryFrom(approval.PayloadJson), approval.Id);
                }
                if (approve && approval.Kind == AgentApprovalKind.RemediationAction)
                {
                    // An Open action without owner or target date; management or the team completes it.
                    var r = RemediationFrom(approval.PayloadJson);
                    approval.CreatedEntityId = _findings.StoreAiRemediation(approval.EngagementId, r.FindingId, r.Description, approval.Id);
                }
                approval.Status = approve ? AgentApprovalStatus.Approved : AgentApprovalStatus.Rejected;
                approval.DecidedByUserId = Access.CurrentUserId;
                approval.DecidedUtc = DateTime.UtcNow;
                approval.DecisionNote = text;
                Db.SaveChanges();

                if (approval.Kind == AgentApprovalKind.Decision) ResumeAfterDecision(approval, approve, text, access);

                Audit(approve ? AuditActions.AgentApprovalApproved : AuditActions.AgentApprovalRejected, approval.OrganisationId, "AgentApproval", approval.Id,
                    "Run=" + approval.RunId + "; Kind=" + approval.Kind + "; InjectionSuspected=" + approval.InjectionSuspected +
                    (approval.CreatedEntityId.HasValue ? "; Created=" + CreatedKind(approval.Kind) + " " + approval.CreatedEntityId : ""));
            }, "This proposal was decided by someone else. Reload and try again.");
        }

        private void ResumeAfterDecision(AgentApproval approval, bool approve, string note, EngagementAccess access)
        {
            var run = Db.AgentRuns.Single(r => r.Id == approval.RunId);
            if (run.Status != AgentRunStatus.AwaitingApproval) return;   // cancelled or failed meanwhile
            var last = Db.AgentSteps.Where(s => s.RunId == run.Id).Max(s => s.Sequence);
            var role = access.IsPartner ? "engagement partner" : access.IsLead ? "engagement lead" : "reviewer";
            Db.AgentSteps.Add(new AgentStep
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                Sequence = last + 1,
                Kind = AgentStepKind.Decision,
                ToolName = AgentCatalogue.Tool(AgentTool.RequestHumanApproval).Name,
                Outcome = AgentStepOutcome.Executed,
                ApprovalId = approval.Id,
                ResultText = UntrustedContent.Wrap("human_decision",
                    "The " + role + " " + (approve ? "APPROVED" : "REJECTED") + " question " + approval.Id + "." + (note != null ? " Note: " + note : ""),
                    UntrustedContent.LooksLikeInjection(note), AgentStep.ResultMaxLength),
                CreatedUtc = DateTime.UtcNow
            });
            run.Status = AgentRunStatus.Ready;
            run.StatusReason = "Human answered; continue the run to resume.";
            Db.SaveChanges();
        }

        private static (string Title, string Objectives, List<Regtech.Application.Risk.ProgrammeStepInput> Steps) ProgrammeFrom(string payload)
        {
            using (var doc = JsonDocument.Parse(payload))
            {
                var root = doc.RootElement;
                string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var steps = new List<Regtech.Application.Risk.ProgrammeStepInput>();
                if (root.TryGetProperty("steps", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in arr.EnumerateArray())
                    {
                        var clauses = new List<Guid>();
                        if (s.TryGetProperty("clauseIds", out var c) && c.ValueKind == JsonValueKind.Array)
                            foreach (var id in c.EnumerateArray())
                                if (id.ValueKind == JsonValueKind.String && Guid.TryParse(id.GetString(), out var g)) clauses.Add(g);
                        steps.Add(new Regtech.Application.Risk.ProgrammeStepInput { Area = S(s, "area"), Procedure = S(s, "procedure"), ClauseIds = clauses });
                    }
                }
                return (S(root, "title"), S(root, "objectives"), steps);
            }
        }

        private static string CreatedKind(AgentApprovalKind kind)
        {
            switch (kind)
            {
                case AgentApprovalKind.AuditProgramme: return "Programme";
                case AgentApprovalKind.WorkpaperNarrative: return "WorkpaperAiDraft";
                case AgentApprovalKind.Finding: return "Finding";
                case AgentApprovalKind.ReportSummary: return "ReportAiSummary";
                case AgentApprovalKind.RemediationAction: return "RemediationAction";
                default: return "EvidenceRequest";
            }
        }

        private static string ReportSummaryFrom(string payload)
        {
            using (var doc = JsonDocument.Parse(payload)) return doc.RootElement.GetProperty("summary").GetString();
        }

        private static (Guid FindingId, string Description) RemediationFrom(string payload)
        {
            using (var doc = JsonDocument.Parse(payload))
            {
                var root = doc.RootElement;
                return (Guid.Parse(root.GetProperty("findingId").GetString()), root.GetProperty("description").GetString());
            }
        }

        private static (Guid WorkpaperId, string Narrative) NarrativeFrom(string payload)
        {
            using (var doc = JsonDocument.Parse(payload))
            {
                var root = doc.RootElement;
                return (Guid.Parse(root.GetProperty("workpaperId").GetString()), root.GetProperty("narrative").GetString());
            }
        }

        private static EvidenceRequestInput EvidenceInputFrom(string payload)
        {
            using (var doc = JsonDocument.Parse(payload))
            {
                var root = doc.RootElement;
                string S(string n) => root.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var due = S("dueDate");
                var branch = S("branchId");
                return new EvidenceRequestInput
                {
                    Title = S("title"),
                    Category = S("category"),
                    Description = S("description"),
                    DueDate = due != null ? DateTime.ParseExact(due, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : (DateTime?)null,
                    BusinessUnitId = branch != null ? Guid.Parse(branch) : (Guid?)null,
                    Confidentiality = ConfidentialityClass.Confidential
                };
            }
        }
    }
}
