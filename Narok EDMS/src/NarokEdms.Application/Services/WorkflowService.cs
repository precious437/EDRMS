using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Policy;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;
using TaskStatus = NarokEdms.Domain.Enums.TaskStatus;

namespace NarokEdms.Application.Services;

/// <summary>
/// Configurable Business Process & Task Routing Engine.
/// Satisfies TOR Section 6.4, 7.1–7.3, Appendix B, AT-03, AT-04, and AT-15.
/// </summary>
public sealed class WorkflowService
{
    private readonly IEdmsStore _store;
    private readonly AccessControlEngine _policy;
    private readonly AuditService _audit;

    public WorkflowService(IEdmsStore store, AccessControlEngine policy, AuditService audit)
    {
        _store = store;
        _policy = policy;
        _audit = audit;
    }

    /// <summary>AT-15 / WF-01: Register or version a department-specific workflow without source-code edits.</summary>
    public WorkflowDefinition RegisterWorkflowDefinition(
        string code,
        string name,
        Guid? departmentUnitId,
        WorkflowMode mode,
        List<WorkflowStageDefinition> stages,
        Guid actorStaffId)
    {
        if (stages.Count == 0)
        {
            throw new InvalidOperationException("Workflow definition must contain at least one stage.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var nextVersion = _store.WorkflowDefinitions
            .Where(w => w.Code == normalizedCode)
            .Select(w => w.Version)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var def = new WorkflowDefinition
        {
            Code = normalizedCode,
            Version = nextVersion,
            Name = name.Trim(),
            DepartmentUnitId = departmentUnitId,
            Mode = mode,
            IsActive = true,
            CreatedByStaffId = actorStaffId
        };
        def.Stages.AddRange(stages.OrderBy(s => s.Order));
        _store.WorkflowDefinitions.Add(def);

        _audit.Record(actorStaffId, null, "WORKFLOW_DEFINITION_SAVED", "WorkflowDefinition", def.Id.ToString(),
            AuditResult.Success, $"Configured workflow {def.Code} v{def.Version} ({def.Stages.Count} stages) via runtime config.");
        return def;
    }

    /// <summary>Start a workflow instance and route its first task to the stage's Position queue.</summary>
    public (WorkflowInstance Instance, WorkflowTask InitialTask) StartWorkflow(
        string workflowCode,
        Guid caseFileId,
        Guid? documentId,
        Guid startedByStaffId,
        string priority = "NORMAL",
        bool restrictedCoverOnly = false)
    {
        var def = _store.WorkflowDefinitions
            .Where(w => w.Code == workflowCode.Trim().ToUpperInvariant() && w.IsActive)
            .OrderByDescending(w => w.Version)
            .FirstOrDefault()
            ?? throw new InvalidOperationException($"Active workflow '{workflowCode}' not found.");

        var firstStage = def.Stages[0];
        var targetPosition = _store.Positions.FirstOrDefault(p => p.Code == firstStage.TargetPositionCode)
            ?? throw new InvalidOperationException($"Target position '{firstStage.TargetPositionCode}' not found.");

        var instance = new WorkflowInstance
        {
            WorkflowDefinitionId = def.Id,
            WorkflowCode = def.Code,
            CaseFileId = caseFileId,
            DocumentId = documentId,
            CurrentState = firstStage.TargetWorkflowState,
            CurrentStageIndex = 0,
            Priority = priority,
            SlaDueAt = DateTimeOffset.UtcNow.AddHours(firstStage.SlaHours),
            StartedByStaffId = startedByStaffId
        };
        _store.WorkflowInstances.Add(instance);

        var task = new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            CaseFileId = caseFileId,
            DocumentId = documentId,
            StageName = firstStage.StageName,
            SenderStaffId = startedByStaffId,
            IntendedPositionId = targetPosition.Id,
            Status = TaskStatus.Pending,
            DueAt = DateTimeOffset.UtcNow.AddHours(firstStage.SlaHours),
            RestrictedCoverOnly = restrictedCoverOnly,
            Instructions = $"Routed to {targetPosition.Title} for stage '{firstStage.StageName}'"
        };
        _store.Tasks.Add(task);

        _audit.Record(startedByStaffId, targetPosition.Id, "WORKFLOW_STARTED", "WorkflowInstance", instance.Id.ToString(),
            AuditResult.Success, $"Started {def.Code} v{def.Version}; routed task to position {targetPosition.Code}");
        return (instance, task);
    }

    /// <summary>
    /// WF-07: Office secretariat acknowledges and triages an incoming item into an executive's action queue
    /// WITHOUT using or impersonating the executive's credentials.
    /// </summary>
    public WorkflowTask SecretariatTriage(Guid taskId, Guid secretariatStaffId, string triageNote)
    {
        var task = _store.Tasks.FirstOrDefault(t => t.Id == taskId)
            ?? throw new InvalidOperationException("Task not found.");
        var staff = _store.StaffIdentities.FirstOrDefault(s => s.Id == secretariatStaffId)
            ?? throw new InvalidOperationException("Secretariat staff not found.");

        if (!staff.Roles.Contains(SystemRole.SecretariatOfficer))
        {
            throw new UnauthorizedAccessException("Only authorized Secretariat Officers may perform office triage (WF-07).");
        }

        task.SecretariatTriageByStaffId = secretariatStaffId;
        task.AcknowledgedAt = DateTimeOffset.UtcNow;
        task.Status = TaskStatus.Acknowledged;
        task.Instructions = $"{task.Instructions} | Secretariat triage ({staff.FullName}): {triageNote}";

        var instance = _store.WorkflowInstances.First(w => w.Id == task.WorkflowInstanceId);
        instance.CurrentState = WorkflowState.ReceivedAcknowledged;

        _store.TaskDecisions.Add(new TaskDecision
        {
            TaskId = task.Id,
            WorkflowInstanceId = instance.Id,
            SenderStaffId = task.SenderStaffId,
            IntendedPositionId = task.IntendedPositionId,
            ActualActorStaffId = secretariatStaffId,
            TimeSent = task.SentAt,
            TimeAcknowledged = task.AcknowledgedAt,
            Action = WorkflowAction.Acknowledge,
            Remarks = $"[SECRETARIAT TRIAGE — NO IMPERSONATION] {triageNote}",
            NextOwnerPositionId = task.IntendedPositionId
        });

        _audit.Record(secretariatStaffId, task.IntendedPositionId, "SECRETARIAT_TRIAGE", "WorkflowTask", task.Id.ToString(),
            AuditResult.Success, $"Secretariat acknowledged item for position {task.IntendedPositionId} without impersonating officer.");
        return task;
    }

    /// <summary>
    /// Execute a workflow action (Minute, Approve, ReturnForCorrection, Dispatch, Close, etc.)
    /// recording the full WF-08 handoff chain and advancing to the next Position queue.
    /// Enforces AT-04: expired delegates are immediately rejected.
    /// </summary>
    public (TaskDecision Decision, WorkflowTask? NextTask) ActOnTask(
        Guid taskId,
        Guid actorStaffId,
        WorkflowAction action,
        string remarks,
        Guid? explicitNextPositionId = null,
        DateTimeOffset? evaluatedAt = null)
    {
        var now = evaluatedAt ?? DateTimeOffset.UtcNow;
        var task = _store.Tasks.FirstOrDefault(t => t.Id == taskId)
            ?? throw new InvalidOperationException("Workflow task not found.");
        var instance = _store.WorkflowInstances.First(w => w.Id == task.WorkflowInstanceId);
        var def = _store.WorkflowDefinitions.First(d => d.Id == instance.WorkflowDefinitionId);

        // Verify actor holds the intended Position either substantively or via active non-expired Delegation (AT-04)
        var effectivePositions = _policy.GetEffectivePositionIds(actorStaffId, now);
        if (!effectivePositions.Contains(task.IntendedPositionId))
        {
            _audit.Record(actorStaffId, task.IntendedPositionId, "WORKFLOW_ACTION_DENIED", "WorkflowTask",
                task.Id.ToString(), AuditResult.Deny, "Actor does not hold active position or valid non-expired delegation (AT-04).");
            throw new UnauthorizedAccessException("Access denied: you do not hold an active assignment or valid delegation for this position queue.");
        }

        // Identify whether acting via delegation (recorded in delegate's own name - Section 8.2)
        var activeDelegation = _store.Delegations.FirstOrDefault(d =>
            d.DelegateStaffId == actorStaffId &&
            d.PositionId == task.IntendedPositionId &&
            d.IsValidAt(now));

        // Update current task & record minute if provided
        task.ActualRecipientStaffId = actorStaffId;
        task.DelegatedViaId = activeDelegation?.Id;
        task.AcknowledgedAt ??= now;
        task.CompletedAt = now;
        task.Status = TaskStatus.Completed;

        if (!string.IsNullOrWhiteSpace(remarks))
        {
            _store.CommentsMinutes.Add(new CommentMinute
            {
                CaseFileId = task.CaseFileId,
                DocumentId = task.DocumentId,
                TaskId = task.Id,
                AuthorStaffId = actorStaffId,
                AuthorPositionId = task.IntendedPositionId,
                EntryType = action == WorkflowAction.Minute ? "MINUTE" : "OFFICIAL_ENDORSEMENT",
                Visibility = "WORKFLOW",
                Body = remarks
            });
        }

        // Determine next stage & next owner position
        WorkflowTask? nextTask = null;
        Guid? nextPositionId = explicitNextPositionId;

        if (action == WorkflowAction.ReturnForCorrection || action == WorkflowAction.RequestInformation)
        {
            instance.CurrentState = WorkflowState.ReturnedForInformation;
            var prevIndex = Math.Max(0, instance.CurrentStageIndex - 1);
            instance.CurrentStageIndex = prevIndex;
            var returnStage = def.Stages[prevIndex];
            nextPositionId ??= _store.Positions.First(p => p.Code == returnStage.TargetPositionCode).Id;
            nextTask = CreateNextTask(instance, returnStage.StageName, actorStaffId, nextPositionId.Value, returnStage.SlaHours,
                $"Returned for correction: {remarks}", task.RestrictedCoverOnly);
        }
        else if (action is WorkflowAction.Close or WorkflowAction.Archive or WorkflowAction.Reject)
        {
            instance.CurrentState = action switch
            {
                WorkflowAction.Close => WorkflowState.Closed,
                WorkflowAction.Archive => WorkflowState.Archived,
                _ => WorkflowState.Rejected
            };
            instance.CompletedAt = now;
        }
        else
        {
            instance.CurrentState = MapActionToState(action, instance.CurrentState);
            var nextStageIndex = instance.CurrentStageIndex + 1;
            if (nextStageIndex < def.Stages.Count)
            {
                instance.CurrentStageIndex = nextStageIndex;
                var nextStage = def.Stages[nextStageIndex];
                nextPositionId ??= _store.Positions.First(p => p.Code == nextStage.TargetPositionCode).Id;
                instance.CurrentState = nextStage.TargetWorkflowState;
                nextTask = CreateNextTask(instance, nextStage.StageName, actorStaffId, nextPositionId.Value, nextStage.SlaHours,
                    remarks, task.RestrictedCoverOnly);
            }
            else if (explicitNextPositionId.HasValue)
            {
                nextTask = CreateNextTask(instance, "Ad-hoc Referral", actorStaffId, explicitNextPositionId.Value, 24,
                    remarks, task.RestrictedCoverOnly);
            }
            else
            {
                instance.CompletedAt = now;
            }
        }

        // Record WF-08 complete handoff tuple
        var decision = new TaskDecision
        {
            TaskId = task.Id,
            WorkflowInstanceId = instance.Id,
            SenderStaffId = task.SenderStaffId,
            IntendedPositionId = task.IntendedPositionId,
            ActualActorStaffId = actorStaffId,
            DelegatedViaId = activeDelegation?.Id,
            TimeSent = task.SentAt,
            TimeAcknowledged = task.AcknowledgedAt,
            Action = action,
            Remarks = remarks,
            NextOwnerPositionId = nextTask?.IntendedPositionId
        };
        _store.TaskDecisions.Add(decision);

        _audit.Record(actorStaffId, task.IntendedPositionId, $"WORKFLOW_{action.ToString().ToUpperInvariant()}",
            "WorkflowTask", task.Id.ToString(), AuditResult.Success,
            $"Action={action}; NextOwner={nextTask?.IntendedPositionId?.ToString() ?? "COMPLETE"}; Delegated={activeDelegation is not null}");

        return (decision, nextTask);
    }

    /// <summary>WF-04: Unified inbox for a staff member across all active positions & non-expired delegations.</summary>
    public IReadOnlyList<WorkflowTask> GetInboxForStaff(Guid staffId, DateTimeOffset? atTime = null)
    {
        var now = atTime ?? DateTimeOffset.UtcNow;
        var positions = _policy.GetEffectivePositionIds(staffId, now);
        return _store.Tasks
            .Where(t => positions.Contains(t.IntendedPositionId) &&
                        t.Status is not (TaskStatus.Completed or TaskStatus.Recalled))
            .OrderByDescending(t => t.SentAt)
            .ToList();
    }

    private WorkflowTask CreateNextTask(
        WorkflowInstance instance,
        string stageName,
        Guid senderStaffId,
        Guid nextPositionId,
        int slaHours,
        string instructions,
        bool restrictedCoverOnly)
    {
        var next = new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            CaseFileId = instance.CaseFileId,
            DocumentId = instance.DocumentId,
            StageName = stageName,
            SenderStaffId = senderStaffId,
            IntendedPositionId = nextPositionId,
            Status = TaskStatus.Pending,
            DueAt = DateTimeOffset.UtcNow.AddHours(slaHours),
            RestrictedCoverOnly = restrictedCoverOnly,
            Instructions = instructions
        };
        _store.Tasks.Add(next);
        return next;
    }

    private static WorkflowState MapActionToState(WorkflowAction action, WorkflowState current) => action switch
    {
        WorkflowAction.Acknowledge => WorkflowState.ReceivedAcknowledged,
        WorkflowAction.Review or WorkflowAction.Minute => WorkflowState.UnderReview,
        WorkflowAction.Recommend or WorkflowAction.Endorse => WorkflowState.Recommended,
        WorkflowAction.Approve => WorkflowState.Approved,
        WorkflowAction.Sign => WorkflowState.Signed,
        WorkflowAction.Dispatch => WorkflowState.Dispatched,
        _ => current
    };
}

