using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Interfaces;

public sealed record StoredObjectResult(
    bool Accepted,
    string ObjectKey,
    string Sha256Hash,
    long SizeBytes,
    string ScanStatus,
    string? QuarantineReason = null);

public sealed record PkiSignResult(
    string SignatureValue,
    string SignerPublicKeyPem,
    string CertificateSerial,
    string CertificateIssuer,
    string RevocationStatus,
    DateTimeOffset TrustedTimestamp);

public sealed record PkiVerifyResult(
    bool IsValid,
    bool DigestMatches,
    bool CertificateValid,
    string StatusMessage);

public interface IObjectStore
{
    StoredObjectResult StoreWithMalwareCheck(string fileName, string mimeType, byte[] content);
    byte[]? Retrieve(string objectKey);
    string ComputeSha256(byte[] content);
    IReadOnlyCollection<string> ListQuarantinedFiles();
}

public interface IPkiTrustProvider
{
    PkiSignResult SignDigest(StaffIdentity signer, Position position, string documentSha256, bool mfaVerified);
    PkiVerifyResult VerifySignature(Signature signature, string currentDocumentSha256);
}

public interface IIntegrationGateway
{
    IntegrationEvent DispatchEvent(IntegrationSystem system, string idempotencyKey, object payload);
    IReadOnlyList<IntegrationEvent> GetEvents();
    void DisableClient(IntegrationSystem system, string reason);
    bool IsEnabled(IntegrationSystem system);
}

public interface IEdmsStore
{
    List<OrganizationUnit> OrganizationUnits { get; }
    List<Office> Offices { get; }
    List<Position> Positions { get; }
    List<StaffIdentity> StaffIdentities { get; }
    List<PositionAssignment> PositionAssignments { get; }
    List<Delegation> Delegations { get; }
    List<Registry> Registries { get; }
    List<RecordCategory> RecordCategories { get; }
    List<Classification> Classifications { get; }
    List<RetentionRule> RetentionRules { get; }
    List<CaseFile> CaseFiles { get; }
    List<FileVolume> FileVolumes { get; }
    List<Document> Documents { get; }
    List<DocumentVersion> DocumentVersions { get; }
    List<RecordDeclaration> RecordDeclarations { get; }
    List<RecordMetadata> RecordMetadata { get; }
    List<PhysicalAsset> PhysicalAssets { get; }
    List<PhysicalMovement> PhysicalMovements { get; }
    List<WorkflowDefinition> WorkflowDefinitions { get; }
    List<WorkflowInstance> WorkflowInstances { get; }
    List<WorkflowTask> Tasks { get; }
    List<TaskDecision> TaskDecisions { get; }
    List<CommentMinute> CommentsMinutes { get; }
    List<AccessGrant> AccessGrants { get; }
    List<Approval> Approvals { get; }
    List<Signature> Signatures { get; }
    List<Stamp> Stamps { get; }
    List<Dispatch> Dispatches { get; }
    List<LegalHold> LegalHolds { get; }
    List<DisposalAuthority> DisposalAuthorities { get; }
    List<AuditEvent> AuditEvents { get; }
    List<IntegrationEvent> IntegrationEvents { get; }
    List<Notification> Notifications { get; }
    List<SearchIndexReference> SearchIndexReferences { get; }

    void SaveChanges();
    string ExportBackupSnapshotJson();
    void RestoreFromBackupSnapshotJson(string snapshotJson);
}

