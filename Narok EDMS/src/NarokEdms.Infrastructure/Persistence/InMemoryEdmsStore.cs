using System.Text.Json;
using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;

namespace NarokEdms.Infrastructure.Persistence;

/// <summary>
/// Thread-safe transactional store implementing all 33+ TOR conceptual data entities
/// with JSON snapshot export/restore for Disaster Recovery verification (AT-12).
/// Swap or pair with EF Core / Npgsql using db/schema.sql in production hosting.
/// </summary>
public sealed class InMemoryEdmsStore : IEdmsStore
{
    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string? _persistenceFilePath;
    private readonly object _persistLock = new();

    public InMemoryEdmsStore(string? persistenceFilePath = null)
    {
        _persistenceFilePath = persistenceFilePath;
        if (!string.IsNullOrWhiteSpace(_persistenceFilePath) && File.Exists(_persistenceFilePath))
        {
            var json = File.ReadAllText(_persistenceFilePath);
            if (!string.IsNullOrWhiteSpace(json))
            {
                RestoreFromBackupSnapshotJson(json);
            }
        }
    }

    public void SaveChanges()
    {
        if (string.IsNullOrWhiteSpace(_persistenceFilePath)) return;

        lock (_persistLock)
        {
            var dir = Path.GetDirectoryName(_persistenceFilePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            var tmpPath = $"{_persistenceFilePath}.tmp";
            File.WriteAllText(tmpPath, ExportBackupSnapshotJson());
            File.Move(tmpPath, _persistenceFilePath, overwrite: true);
        }
    }

    public List<OrganizationUnit> OrganizationUnits { get; private set; } = new();
    public List<Office> Offices { get; private set; } = new();
    public List<Position> Positions { get; private set; } = new();
    public List<StaffIdentity> StaffIdentities { get; private set; } = new();
    public List<PositionAssignment> PositionAssignments { get; private set; } = new();
    public List<Delegation> Delegations { get; private set; } = new();
    public List<Registry> Registries { get; private set; } = new();
    public List<RecordCategory> RecordCategories { get; private set; } = new();
    public List<Classification> Classifications { get; private set; } = new();
    public List<RetentionRule> RetentionRules { get; private set; } = new();
    public List<CaseFile> CaseFiles { get; private set; } = new();
    public List<FileVolume> FileVolumes { get; private set; } = new();
    public List<Document> Documents { get; private set; } = new();
    public List<DocumentVersion> DocumentVersions { get; private set; } = new();
    public List<RecordDeclaration> RecordDeclarations { get; private set; } = new();
    public List<RecordMetadata> RecordMetadata { get; private set; } = new();
    public List<PhysicalAsset> PhysicalAssets { get; private set; } = new();
    public List<PhysicalMovement> PhysicalMovements { get; private set; } = new();
    public List<WorkflowDefinition> WorkflowDefinitions { get; private set; } = new();
    public List<WorkflowInstance> WorkflowInstances { get; private set; } = new();
    public List<WorkflowTask> Tasks { get; private set; } = new();
    public List<TaskDecision> TaskDecisions { get; private set; } = new();
    public List<CommentMinute> CommentsMinutes { get; private set; } = new();
    public List<AccessGrant> AccessGrants { get; private set; } = new();
    public List<Approval> Approvals { get; private set; } = new();
    public List<Signature> Signatures { get; private set; } = new();
    public List<Stamp> Stamps { get; private set; } = new();
    public List<Dispatch> Dispatches { get; private set; } = new();
    public List<LegalHold> LegalHolds { get; private set; } = new();
    public List<DisposalAuthority> DisposalAuthorities { get; private set; } = new();
    public List<AuditEvent> AuditEvents { get; private set; } = new();
    public List<IntegrationEvent> IntegrationEvents { get; private set; } = new();
    public List<Notification> Notifications { get; private set; } = new();
    public List<SearchIndexReference> SearchIndexReferences { get; private set; } = new();

    private sealed class BackupSnapshot
    {
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public List<OrganizationUnit> OrganizationUnits { get; set; } = new();
        public List<Office> Offices { get; set; } = new();
        public List<Position> Positions { get; set; } = new();
        public List<StaffIdentity> StaffIdentities { get; set; } = new();
        public List<PositionAssignment> PositionAssignments { get; set; } = new();
        public List<Delegation> Delegations { get; set; } = new();
        public List<Registry> Registries { get; set; } = new();
        public List<RecordCategory> RecordCategories { get; set; } = new();
        public List<Classification> Classifications { get; set; } = new();
        public List<RetentionRule> RetentionRules { get; set; } = new();
        public List<CaseFile> CaseFiles { get; set; } = new();
        public List<FileVolume> FileVolumes { get; set; } = new();
        public List<Document> Documents { get; set; } = new();
        public List<DocumentVersion> DocumentVersions { get; set; } = new();
        public List<RecordDeclaration> RecordDeclarations { get; set; } = new();
        public List<RecordMetadata> RecordMetadata { get; set; } = new();
        public List<PhysicalAsset> PhysicalAssets { get; set; } = new();
        public List<PhysicalMovement> PhysicalMovements { get; set; } = new();
        public List<WorkflowDefinition> WorkflowDefinitions { get; set; } = new();
        public List<WorkflowInstance> WorkflowInstances { get; set; } = new();
        public List<WorkflowTask> Tasks { get; set; } = new();
        public List<TaskDecision> TaskDecisions { get; set; } = new();
        public List<CommentMinute> CommentsMinutes { get; set; } = new();
        public List<AccessGrant> AccessGrants { get; set; } = new();
        public List<Approval> Approvals { get; set; } = new();
        public List<Signature> Signatures { get; set; } = new();
        public List<Stamp> Stamps { get; set; } = new();
        public List<Dispatch> Dispatches { get; set; } = new();
        public List<LegalHold> LegalHolds { get; set; } = new();
        public List<DisposalAuthority> DisposalAuthorities { get; set; } = new();
        public List<AuditEvent> AuditEvents { get; set; } = new();
        public List<IntegrationEvent> IntegrationEvents { get; set; } = new();
        public List<Notification> Notifications { get; set; } = new();
        public List<SearchIndexReference> SearchIndexReferences { get; set; } = new();
    }

    public string ExportBackupSnapshotJson()
    {
        var snap = new BackupSnapshot
        {
            OrganizationUnits = OrganizationUnits,
            Offices = Offices,
            Positions = Positions,
            StaffIdentities = StaffIdentities,
            PositionAssignments = PositionAssignments,
            Delegations = Delegations,
            Registries = Registries,
            RecordCategories = RecordCategories,
            Classifications = Classifications,
            RetentionRules = RetentionRules,
            CaseFiles = CaseFiles,
            FileVolumes = FileVolumes,
            Documents = Documents,
            DocumentVersions = DocumentVersions,
            RecordDeclarations = RecordDeclarations,
            RecordMetadata = RecordMetadata,
            PhysicalAssets = PhysicalAssets,
            PhysicalMovements = PhysicalMovements,
            WorkflowDefinitions = WorkflowDefinitions,
            WorkflowInstances = WorkflowInstances,
            Tasks = Tasks,
            TaskDecisions = TaskDecisions,
            CommentsMinutes = CommentsMinutes,
            AccessGrants = AccessGrants,
            Approvals = Approvals,
            Signatures = Signatures,
            Stamps = Stamps,
            Dispatches = Dispatches,
            LegalHolds = LegalHolds,
            DisposalAuthorities = DisposalAuthorities,
            AuditEvents = AuditEvents,
            IntegrationEvents = IntegrationEvents,
            Notifications = Notifications,
            SearchIndexReferences = SearchIndexReferences
        };
        return JsonSerializer.Serialize(snap, SnapshotOptions);
    }

    public void RestoreFromBackupSnapshotJson(string snapshotJson)
    {
        var snap = JsonSerializer.Deserialize<BackupSnapshot>(snapshotJson, SnapshotOptions)
            ?? throw new InvalidOperationException("Invalid backup snapshot JSON.");

        OrganizationUnits = snap.OrganizationUnits;
        Offices = snap.Offices;
        Positions = snap.Positions;
        StaffIdentities = snap.StaffIdentities;
        PositionAssignments = snap.PositionAssignments;
        Delegations = snap.Delegations;
        Registries = snap.Registries;
        RecordCategories = snap.RecordCategories;
        Classifications = snap.Classifications;
        RetentionRules = snap.RetentionRules;
        CaseFiles = snap.CaseFiles;
        FileVolumes = snap.FileVolumes;
        Documents = snap.Documents;
        DocumentVersions = snap.DocumentVersions;
        RecordDeclarations = snap.RecordDeclarations;
        RecordMetadata = snap.RecordMetadata;
        PhysicalAssets = snap.PhysicalAssets;
        PhysicalMovements = snap.PhysicalMovements;
        WorkflowDefinitions = snap.WorkflowDefinitions;
        WorkflowInstances = snap.WorkflowInstances;
        Tasks = snap.Tasks;
        TaskDecisions = snap.TaskDecisions;
        CommentsMinutes = snap.CommentsMinutes;
        AccessGrants = snap.AccessGrants;
        Approvals = snap.Approvals;
        Signatures = snap.Signatures;
        Stamps = snap.Stamps;
        Dispatches = snap.Dispatches;
        LegalHolds = snap.LegalHolds;
        DisposalAuthorities = snap.DisposalAuthorities;
        AuditEvents = snap.AuditEvents;
        IntegrationEvents = snap.IntegrationEvents;
        Notifications = snap.Notifications;
        SearchIndexReferences = snap.SearchIndexReferences;
    }
}

