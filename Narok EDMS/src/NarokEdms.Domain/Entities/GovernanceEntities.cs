using NarokEdms.Domain.Enums;

namespace NarokEdms.Domain.Entities;

/// <summary>Entity 24: Purposeful, time-bounded AccessGrant (HR-03, Section 8.2 break-glass).</summary>
public sealed class AccessGrant
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string ResourceType { get; set; } = "CASE_FILE"; // CASE_FILE, DOCUMENT
    public Guid ResourceId { get; set; }
    public Guid GranteeStaffId { get; set; }
    public Guid GrantedByStaffId { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public HashSet<string> Permissions { get; init; } = new() { "VIEW_METADATA", "VIEW_CONTENT" };
    public bool IsBreakGlass { get; set; }
    public DateTimeOffset StartsAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    public bool IsActiveAt(DateTimeOffset timestamp) =>
        RevokedAt is null && timestamp >= StartsAt && timestamp <= ExpiresAt;
}

/// <summary>Entity 25: Internal workflow Approval (explicitly distinct from PKI Signature - SIG-01, AT-05).</summary>
public sealed class Approval
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid DocumentVersionId { get; set; }
    public Guid ApproverStaffId { get; set; }
    public Guid ApproverPositionId { get; set; }
    public Guid? DelegationId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string Comments { get; set; } = string.Empty;
    public DateTimeOffset ApprovedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Entity 26: Certificate-based Digital Signature & verification evidence (SIG-02..09, AT-05, AT-06).
/// </summary>
public sealed class Signature
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid DocumentVersionId { get; set; }
    public Guid SignerStaffId { get; set; }
    public Guid SignerPositionId { get; set; }
    public string SignerPositionCode { get; set; } = string.Empty;
    public string SignerRoleTitle { get; set; } = string.Empty;
    public SignatureLevel SignatureLevel { get; set; }
    public int SigningOrder { get; set; } = 1;
    public string DocumentSha256 { get; set; } = string.Empty;
    public string SignatureValue { get; set; } = string.Empty;
    public string SignerPublicKeyPem { get; set; } = string.Empty; // Public key only (SIG-07)
    public string CertificateSerial { get; set; } = string.Empty;
    public string CertificateIssuer { get; set; } = "GovCA / National PKI Kenya";
    public string RevocationStatus { get; set; } = "VALID";
    public DateTimeOffset TrustedTimestamp { get; init; } = DateTimeOffset.UtcNow;
    public string PublicVerificationCode { get; set; } = string.Empty; // SIG-08 public-safe QR code
    public bool MfaVerified { get; set; }
    public Guid? WorkflowInstanceId { get; set; }
}

/// <summary>Entity 27: Business Stamp with cryptographically verifiable authorization record (SIG-05/06).</summary>
public sealed class Stamp
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid DocumentVersionId { get; set; }
    public StampType StampType { get; set; }
    public Guid AppliedByStaffId { get; set; }
    public Guid AppliedPositionId { get; set; }
    public string AuthorizationHash { get; set; } = string.Empty;
    public string ReferenceOverprint { get; set; } = string.Empty;
    public DateTimeOffset AppliedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 28: Tamper-evident outgoing Dispatch register (COM-02, AT-03, AT-13).</summary>
public sealed class Dispatch
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string DispatchReference { get; set; } = string.Empty;
    public Guid CaseFileId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid DocumentVersionId { get; set; }
    public DispatchChannel Channel { get; set; }
    public string Addressee { get; set; } = string.Empty;
    public Guid DispatchingStaffId { get; set; }
    public string DeliveryProof { get; set; } = string.Empty;
    public bool IsExternalRelease { get; set; }
    public DateTimeOffset DispatchedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 29: LegalHold blocking deletion/disposal (GOV-02, AT-08).</summary>
public sealed class LegalHold
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string HoldReference { get; set; } = string.Empty;
    public string TargetType { get; set; } = "DOCUMENT"; // CASE_FILE, DOCUMENT
    public Guid TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LegalHoldAuthority AuthorityType { get; set; }
    public Guid PlacedByStaffId { get; set; }
    public DateTimeOffset PlacedAt { get; init; } = DateTimeOffset.UtcNow;
    public Guid? ReleasedByStaffId { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Entity 30: Dual-control authorized DisposalAuthority & Destruction Certificate (GOV-01, AT-08).</summary>
public sealed class DisposalAuthority
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string CertificateNumber { get; init; } = string.Empty;
    public Guid RecordDeclarationId { get; init; }
    public DisposalAction Action { get; init; }
    public string AppraisalNotes { get; init; } = string.Empty;
    public Guid ProposedByStaffId { get; init; }
    public Guid ApprovedByStaffId { get; init; }
    public DateTimeOffset ExecutedAt { get; init; } = DateTimeOffset.UtcNow;
    public string PreservationDigest { get; init; } = string.Empty;
}

/// <summary>Entity 31: Append-only SHA-256 hash-chained AuditEvent (Section 10, AT-14).</summary>
public sealed class AuditEvent
{
    public long SequenceNumber { get; set; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? ActorStaffId { get; set; }
    public Guid? ActorPositionId { get; set; }
    public string SourceIp { get; set; } = "127.0.0.1";
    public string Action { get; set; } = string.Empty;
    public string ResourceType { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public int? ResourceVersion { get; set; }
    public AuditResult Result { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string PreviousHash { get; set; } = string.Empty;
    public string EventHash { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 32: IntegrationEvent outbox with idempotency and retry tracking (Section 12).</summary>
public sealed class IntegrationEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public IntegrationSystem System { get; set; }
    public string Direction { get; set; } = "OUTBOUND";
    public string IdempotencyKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "PENDING"; // PENDING, DELIVERED, RETRYING, DEAD_LETTER
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 33: Notification supporting metadata-only SMS/WhatsApp alerts (COM-01).</summary>
public sealed class Notification
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid RecipientStaffId { get; set; }
    public string Channel { get; set; } = "INBOX"; // INBOX, EMAIL, SMS_METADATA_ONLY
    public string Subject { get; set; } = string.Empty;
    public string SafeBody { get; set; } = string.Empty;
    public Guid? RelatedEntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset SentAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 34: SearchIndexReference supporting English/Kiswahili synonyms & security trimming (SRC-01..04).</summary>
public sealed class SearchIndexReference
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid CaseFileId { get; set; }
    public Guid OwningUnitId { get; set; }
    public SensitivityLevel SensitivityLevel { get; set; }
    public bool IsSealed { get; set; }
    public string IndexedText { get; set; } = string.Empty;
    public double OcrQualityScore { get; set; } = 100.0;
    public List<string> SynonymTokens { get; init; } = new();
    public DateTimeOffset IndexedAt { get; set; } = DateTimeOffset.UtcNow;
}

