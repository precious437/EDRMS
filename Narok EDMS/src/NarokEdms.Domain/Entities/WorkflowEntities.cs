using NarokEdms.Domain.Enums;
using TaskStatus = NarokEdms.Domain.Enums.TaskStatus;

namespace NarokEdms.Domain.Entities;

public sealed class WorkflowStageDefinition
{
    public int Order { get; set; }
    public string StageName { get; set; } = string.Empty;
    public string TargetPositionCode { get; set; } = string.Empty;
    public WorkflowState TargetWorkflowState { get; set; }
    public List<WorkflowAction> AllowedActions { get; init; } = new();
    public int SlaHours { get; set; } = 24;
    public bool RequiresPkiSignature { get; set; }
    public bool AllowSecretariatTriage { get; set; }
}

/// <summary>
/// Entity 19: Versioned WorkflowDefinition configurable without source-code edits (WF-01, AT-15).
/// </summary>
public sealed class WorkflowDefinition
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public Guid? DepartmentUnitId { get; set; }
    public WorkflowMode Mode { get; set; } = WorkflowMode.Serial;
    public List<WorkflowStageDefinition> Stages { get; init; } = new();
    public bool IsActive { get; set; } = true;
    public Guid CreatedByStaffId { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 20: Running WorkflowInstance adhering to Appendix B states.</summary>
public sealed class WorkflowInstance
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkflowDefinitionId { get; set; }
    public string WorkflowCode { get; set; } = string.Empty;
    public Guid CaseFileId { get; set; }
    public Guid? DocumentId { get; set; }
    public WorkflowState CurrentState { get; set; } = WorkflowState.Registered;
    public HashSet<WorkflowParallelState> ParallelStates { get; init; } = new();
    public int CurrentStageIndex { get; set; }
    public string Priority { get; set; } = "NORMAL";
    public DateTimeOffset? SlaDueAt { get; set; }
    public DateTimeOffset? SlaPausedAt { get; set; }
    public Guid StartedByStaffId { get; set; }
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>
/// Entity 21: Task bound to an IntendedPositionId queue so staff transfers do not orphan work (AT-04).
/// Supports WF-07 secretariat triage without impersonating the final approving/signing officer.
/// </summary>
public sealed class WorkflowTask
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkflowInstanceId { get; set; }
    public Guid CaseFileId { get; set; }
    public Guid? DocumentId { get; set; }
    public string StageName { get; set; } = string.Empty;
    public Guid SenderStaffId { get; set; }
    public Guid IntendedPositionId { get; set; }
    public Guid? ActualRecipientStaffId { get; set; }
    public Guid? DelegatedViaId { get; set; }
    public Guid? SecretariatTriageByStaffId { get; set; }
    public TaskStatus Status { get; set; } = TaskStatus.Pending;
    public DateTimeOffset SentAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public bool RestrictedCoverOnly { get; set; }
    public string Instructions { get; set; } = string.Empty;
}

/// <summary>
/// Entity 22: WF-08 handoff ledger:
/// Sender -> Intended Recipient -> Actual Recipient -> Time Sent -> Time Acknowledged -> Decision -> Next Owner.
/// </summary>
public sealed class TaskDecision
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public Guid WorkflowInstanceId { get; set; }
    public Guid SenderStaffId { get; set; }
    public Guid IntendedPositionId { get; set; }
    public Guid ActualActorStaffId { get; set; }
    public Guid? DelegatedViaId { get; set; }
    public DateTimeOffset TimeSent { get; set; }
    public DateTimeOffset? TimeAcknowledged { get; set; }
    public WorkflowAction Action { get; set; }
    public string Remarks { get; set; } = string.Empty;
    public Guid? NextOwnerPositionId { get; set; }
    public DateTimeOffset DecidedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 23: Comment / Minute sheet entry / private annotation / official endorsement (PDF-03).</summary>
public sealed class CommentMinute
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CaseFileId { get; set; }
    public Guid? DocumentId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid AuthorStaffId { get; set; }
    public Guid? AuthorPositionId { get; set; }
    public string EntryType { get; set; } = "MINUTE"; // MINUTE, PRIVATE_ANNOTATION, STICKY_NOTE, OFFICIAL_ENDORSEMENT
    public string Visibility { get; set; } = "WORKFLOW"; // PRIVATE, WORKFLOW, OFFICIAL
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

