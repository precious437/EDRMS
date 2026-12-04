using NarokEdms.Domain.Enums;

namespace NarokEdms.Domain.Entities;

/// <summary>Entity 8: Hierarchical file plan / functional classification category (REC-01).</summary>
public sealed class RecordCategory
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? DefaultRetentionRuleId { get; set; }
    public Guid? OwningUnitId { get; set; }
}

/// <summary>Entity 9: Security classification and handling restrictions.</summary>
public sealed class Classification
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public SensitivityLevel SensitivityLevel { get; set; }
    public bool RequiresMfa { get; set; }
    public bool AllowMobileView { get; set; }
    public bool IsSealedByDefault { get; set; }
    public string LawfulBasis { get; set; } = string.Empty;
}

/// <summary>Entity 10: Retention & disposition schedule rule (REC-08, GOV-01).</summary>
public sealed class RetentionRule
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AuthorityReference { get; set; } = "KNADS Cap 19";
    public string TriggerEvent { get; set; } = "DECLARATION";
    public int ActiveYears { get; set; }
    public int SemiActiveYears { get; set; }
    public DisposalAction FinalDisposition { get; set; } = DisposalAction.ArchivalTransfer;
}

/// <summary>
/// Entity 11: CaseFile / Dossier container relating records to an officer, parcel, project or issue.
/// Supports compartmentalized sealed subfolders (HR-02: disciplinary, medical, payroll, legal).
/// </summary>
public sealed class CaseFile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FileReference { get; set; } = string.Empty;
    public string? LegacyReference { get; set; }
    public string Title { get; set; } = string.Empty;
    public DossierType DossierType { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid ClassificationId { get; set; }
    public SensitivityLevel SensitivityLevel { get; set; }
    public Guid OwningUnitId { get; set; }
    public Guid? RegistryId { get; set; }
    public string? SubjectEntityRef { get; set; } // e.g. Employee Payroll #, Parcel #, Contract #
    public List<string> AlternateSubjectRefs { get; init; } = new(); // HR-05
    public bool IsSealedCompartment { get; set; }
    public string? CompartmentCategory { get; set; } // Disciplinary, Medical, Payroll, Legal
    public Guid? ParentCaseFileId { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN, CLOSED, ARCHIVED, DISPOSED
    public string PublicSafeTrackingCode { get; set; } = string.Empty; // REG-05 / REG-06
    public DateTimeOffset OpenedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }
}

/// <summary>Entity 12: FileVolume within a CaseFile (REC-01, REC-07).</summary>
public sealed class FileVolume
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CaseFileId { get; set; }
    public int VolumeNumber { get; set; } = 1;
    public string VolumeReference { get; set; } = string.Empty;
    public string Status { get; set; } = "OPEN"; // OPEN, CLOSED
    public DateTimeOffset OpenedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }
}

/// <summary>
/// Entity 13: Editable Document work product (distinct from declared immutable Record - Section 5).
/// </summary>
public sealed class Document
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string DocumentReference { get; set; } = string.Empty;
    public Guid CaseFileId { get; set; }
    public Guid? VolumeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SafeCoverTitle { get; set; } = "Restricted County Correspondence"; // REG-06 safe stub
    public string DocumentType { get; set; } = "LETTER";
    public Guid ClassificationId { get; set; }
    public SensitivityLevel SensitivityLevel { get; set; }
    public bool IsSealed { get; set; }
    public Guid OwningUnitId { get; set; }
    public Guid CreatedByStaffId { get; set; }
    public Guid? CheckedOutByStaffId { get; set; }
    public bool IsLocked { get; set; }
    public bool IsDeclaredRecord { get; set; }
    public Guid? SourceDocumentId { get; set; } // Derivative / Redacted release linkage (GOV-03)
    public bool IsRedactedDerivative { get; set; }
    public DocumentLifecycleState LifecycleState { get; set; } = DocumentLifecycleState.Draft;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 14: Immutable DocumentVersion pointing to external ObjectStore (Section 11.2).</summary>
public sealed class DocumentVersion
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int VersionNumber { get; set; }
    public string ObjectKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = "application/pdf";
    public long SizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public bool IsPdfARendition { get; set; }
    public string ScanStatus { get; set; } = "CLEAN"; // CLEAN, QUARANTINED
    public string OcrStatus { get; set; } = "INDEXED";
    public double? OcrQualityScore { get; set; }
    public string ExtractedText { get; set; } = string.Empty;
    public Guid CreatedByStaffId { get; set; }
    public string ChangeNote { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 15: Formal immutable RecordDeclaration (REC-04, AT-08).</summary>
public sealed class RecordDeclaration
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; init; }
    public Guid DeclaredVersionId { get; init; }
    public string RecordReference { get; init; } = string.Empty;
    public Guid DeclaredByStaffId { get; init; }
    public DateTimeOffset DeclaredAt { get; init; } = DateTimeOffset.UtcNow;
    public string IntegritySha256 { get; init; } = string.Empty;
    public Guid RetentionRuleId { get; set; }
    public DateTimeOffset RetentionDueAt { get; set; }
    public Guid CustodianUnitId { get; set; }
    public bool IsImmutable => true;
    public bool IsDisposed { get; set; }
}

/// <summary>Entity 16: Appendix A minimum metadata families with change provenance (SRC-04).</summary>
public sealed class RecordMetadata
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    // Business context
    public string OriginatingOffice { get; set; } = string.Empty;
    public string OwningDepartment { get; set; } = string.Empty;
    public string? RelatedEntityRef { get; set; }
    // Capture provenance
    public string OriginalSource { get; set; } = string.Empty;
    public IntakeChannel Channel { get; set; } = IntakeChannel.WalkInMail;
    public string? ScanOperator { get; set; }
    public string? ScanDeviceOrBatch { get; set; }
    public string QualityStatus { get; set; } = "QA_PASSED";
    // Correspondence
    public string Sender { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Direction { get; set; } = "INCOMING"; // INCOMING, INTERNAL, OUTGOING
    public string Subject { get; set; } = string.Empty;
    public string Priority { get; set; } = "NORMAL";
    public DateTimeOffset? DueDate { get; set; }
    public string? ReceiptNumber { get; set; }
    public string? OriginalReference { get; set; }
    // Provenance trail for manual metadata edits (SRC-04)
    public List<string> ProvenanceHistory { get; init; } = new();
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 17: Physical paper file/volume tracked via barcode/QR (PHY-01..04, AT-07).</summary>
public sealed class PhysicalAsset
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Barcode { get; set; } = string.Empty;
    public Guid? CaseFileId { get; set; }
    public Guid? VolumeId { get; set; }
    public string PaperReference { get; set; } = string.Empty;
    public string Building { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Shelf { get; set; } = string.Empty;
    public string Box { get; set; } = string.Empty;
    public Guid CustodianPositionId { get; set; }
    public Guid? CurrentHolderStaffId { get; set; }
    public string DigitizationStatus { get; set; } = "LINKED_SURROGATE";
    public PhysicalAssetStatus Status { get; set; } = PhysicalAssetStatus.InRegistry;
    public DateTimeOffset? LoanDueAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Entity 18: Physical file custody movement history (PHY-03, AT-07).</summary>
public sealed class PhysicalMovement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PhysicalAssetId { get; set; }
    public PhysicalMovementType MovementType { get; set; }
    public Guid? FromStaffId { get; set; }
    public Guid? ToStaffId { get; set; }
    public string FromLocation { get; set; } = string.Empty;
    public string ToLocation { get; set; } = string.Empty;
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; init; } = DateTimeOffset.UtcNow;
}

