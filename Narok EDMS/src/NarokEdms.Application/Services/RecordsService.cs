using System.Text;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Policy;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

public sealed record LegacyMigrationItem(
    string LegacyReference,
    string Title,
    string FileName,
    string MimeType,
    byte[] ContentBytes,
    string ExpectedSha256,
    double ScanQaScore,
    SensitivityLevel SensitivityLevel);

public sealed record BulkMigrationReport(
    int TotalSubmitted,
    int ImportedCount,
    int ExceptionCount,
    double AverageQaScore,
    bool MeetsPilotQaThreshold,
    List<string> Exceptions,
    List<Guid> ImportedDocumentIds);

/// <summary>
/// Records Lifecycle, HR/Pensions Sealed Compartments, Declaration, Retention, Legal Hold,
/// Dual-Control Disposition, Redacted External Release, and Bulk Migration.
/// Satisfies TOR Section 5, 6.3, 6.5, 6.11, 14 and AT-02, AT-08, AT-09, AT-10, AT-13.
/// </summary>
public sealed class RecordsService
{
    private readonly IEdmsStore _store;
    private readonly IObjectStore _objectStore;
    private readonly AccessControlEngine _policy;
    private readonly AuditService _audit;

    public RecordsService(
        IEdmsStore store,
        IObjectStore objectStore,
        AccessControlEngine policy,
        AuditService audit)
    {
        _store = store;
        _objectStore = objectStore;
        _policy = policy;
        _audit = audit;
    }

    /// <summary>HR-01 & HR-02: Create unique staff dossier with optional sealed compartment subfolder.</summary>
    public CaseFile CreateOrGetStaffDossier(
        string payrollNumber,
        string employeeName,
        Guid hrOwningUnitId,
        Guid registryId,
        Guid actorStaffId,
        string? alternateId = null)
    {
        // HR-05: Prevent duplicate dossiers across transfers, name changes & multiple identifiers
        var existing = _store.CaseFiles.FirstOrDefault(c =>
            c.DossierType == DossierType.StaffPension &&
            !c.IsSealedCompartment &&
            (string.Equals(c.SubjectEntityRef, payrollNumber, StringComparison.OrdinalIgnoreCase) ||
             (alternateId is not null && c.AlternateSubjectRefs.Contains(alternateId, StringComparer.OrdinalIgnoreCase))));

        if (existing is not null)
        {
            if (!string.IsNullOrWhiteSpace(alternateId) && !existing.AlternateSubjectRefs.Contains(alternateId))
            {
                existing.AlternateSubjectRefs.Add(alternateId);
            }
            return existing;
        }

        var restrictedClass = _store.Classifications.First(c => c.SensitivityLevel == SensitivityLevel.Restricted);
        var dossier = new CaseFile
        {
            FileReference = $"NCG/HR/PF/{payrollNumber}",
            Title = $"Master Staff & Pensions Dossier — {employeeName} ({payrollNumber})",
            DossierType = DossierType.StaffPension,
            ClassificationId = restrictedClass.Id,
            SensitivityLevel = SensitivityLevel.Restricted,
            OwningUnitId = hrOwningUnitId,
            RegistryId = registryId,
            SubjectEntityRef = payrollNumber,
            PublicSafeTrackingCode = $"HR-{payrollNumber}"
        };
        if (!string.IsNullOrWhiteSpace(alternateId)) dossier.AlternateSubjectRefs.Add(alternateId);

        _store.CaseFiles.Add(dossier);
        _audit.Record(actorStaffId, null, "STAFF_DOSSIER_CREATED", "CaseFile", dossier.Id.ToString(),
            AuditResult.Success, $"Created unique staff dossier {dossier.FileReference}");
        return dossier;
    }

    /// <summary>HR-02: Create compartmentalized sealed subfolder (Disciplinary, Medical, Payroll, Legal).</summary>
    public CaseFile CreateSealedCompartment(
        Guid parentStaffDossierId,
        string compartmentCategory,
        Guid actorStaffId)
    {
        var parent = _store.CaseFiles.FirstOrDefault(c => c.Id == parentStaffDossierId)
            ?? throw new InvalidOperationException("Parent staff dossier not found.");
        var sealedClass = _store.Classifications.First(c => c.SensitivityLevel == SensitivityLevel.SealedHr);

        var sub = new CaseFile
        {
            FileReference = $"{parent.FileReference}/{compartmentCategory.ToUpperInvariant()}",
            Title = $"Sealed Compartment [{compartmentCategory}] — {parent.SubjectEntityRef}",
            DossierType = DossierType.StaffPension,
            ClassificationId = sealedClass.Id,
            SensitivityLevel = SensitivityLevel.SealedHr,
            OwningUnitId = parent.OwningUnitId,
            RegistryId = parent.RegistryId,
            SubjectEntityRef = parent.SubjectEntityRef,
            IsSealedCompartment = true,
            CompartmentCategory = compartmentCategory,
            ParentCaseFileId = parent.Id,
            PublicSafeTrackingCode = $"SEALED-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
        };

        _store.CaseFiles.Add(sub);
        _audit.Record(actorStaffId, null, "SEALED_COMPARTMENT_CREATED", "CaseFile", sub.Id.ToString(),
            AuditResult.Success, $"Created sealed HR compartment {compartmentCategory} under {parent.FileReference}");
        return sub;
    }

    /// <summary>Upload a new document or version with malware screening (AT-09) & immutability check (REC-04).</summary>
    public (Document Document, DocumentVersion Version) UploadDocument(
        Guid caseFileId,
        string title,
        string documentType,
        string fileName,
        string mimeType,
        byte[] contentBytes,
        Guid actorStaffId,
        string? extractedText = null,
        bool? forceSealed = null)
    {
        var caseFile = _store.CaseFiles.FirstOrDefault(c => c.Id == caseFileId)
            ?? throw new InvalidOperationException("Case file not found.");

        var stored = _objectStore.StoreWithMalwareCheck(fileName, mimeType, contentBytes);
        if (!stored.Accepted)
        {
            _audit.Record(actorStaffId, null, "MALICIOUS_UPLOAD_QUARANTINED", "CaseFile", caseFileId.ToString(),
                AuditResult.Quarantined, stored.QuarantineReason ?? "Blocked payload.");
            throw new InvalidOperationException($"Upload blocked & quarantined: {stored.QuarantineReason}");
        }

        var isSealed = forceSealed ?? caseFile.IsSealedCompartment || caseFile.SensitivityLevel == SensitivityLevel.SealedHr;
        var docCount = _store.Documents.Count(d => d.CaseFileId == caseFileId) + 1;
        var doc = new Document
        {
            DocumentReference = $"{caseFile.FileReference}/D{docCount:D3}",
            CaseFileId = caseFileId,
            Title = title,
            SafeCoverTitle = isSealed ? $"Sealed Record Ref {caseFile.PublicSafeTrackingCode}" : title,
            DocumentType = documentType,
            ClassificationId = caseFile.ClassificationId,
            SensitivityLevel = isSealed ? SensitivityLevel.SealedHr : caseFile.SensitivityLevel,
            IsSealed = isSealed,
            OwningUnitId = caseFile.OwningUnitId,
            CreatedByStaffId = actorStaffId,
            LifecycleState = DocumentLifecycleState.Draft
        };
        _store.Documents.Add(doc);

        var text = extractedText ?? Encoding.UTF8.GetString(contentBytes);
        var ver = new DocumentVersion
        {
            DocumentId = doc.Id,
            VersionNumber = 1,
            ObjectKey = stored.ObjectKey,
            FileName = fileName,
            MimeType = mimeType,
            SizeBytes = stored.SizeBytes,
            Sha256Hash = stored.Sha256Hash,
            ScanStatus = stored.ScanStatus,
            ExtractedText = text,
            CreatedByStaffId = actorStaffId,
            ChangeNote = "Initial version uploaded"
        };
        _store.DocumentVersions.Add(ver);

        _store.SearchIndexReferences.Add(new SearchIndexReference
        {
            DocumentId = doc.Id,
            CaseFileId = caseFileId,
            OwningUnitId = doc.OwningUnitId,
            SensitivityLevel = doc.SensitivityLevel,
            IsSealed = doc.IsSealed,
            IndexedText = $"{doc.DocumentReference} {doc.Title} {text}"
        });

        _audit.Record(actorStaffId, null, "DOCUMENT_UPLOADED", "Document", doc.Id.ToString(),
            AuditResult.Success, $"Uploaded {doc.DocumentReference} (SHA-256: {ver.Sha256Hash[..12]}...)", 1);
        return (doc, ver);
    }

    /// <summary>Create a tracked new version on an editable draft; blocked on declared immutable records (PDF-04, REC-04).</summary>
    public DocumentVersion CheckInNewVersion(
        Guid documentId,
        string fileName,
        string mimeType,
        byte[] contentBytes,
        string changeNote,
        Guid actorStaffId)
    {
        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");

        if (doc.IsDeclaredRecord)
        {
            _audit.Record(actorStaffId, null, "IMMUTABLE_RECORD_EDIT_BLOCKED", "Document", doc.Id.ToString(),
                AuditResult.Deny, "Attempted direct edit of declared immutable record (REC-04/PDF-04).");
            throw new InvalidOperationException("Declared records are immutable; create a superseding or derivative document instead.");
        }

        var stored = _objectStore.StoreWithMalwareCheck(fileName, mimeType, contentBytes);
        if (!stored.Accepted)
        {
            _audit.Record(actorStaffId, null, "MALICIOUS_UPLOAD_QUARANTINED", "Document", doc.Id.ToString(),
                AuditResult.Quarantined, stored.QuarantineReason ?? "Blocked payload.");
            throw new InvalidOperationException($"Upload blocked & quarantined: {stored.QuarantineReason}");
        }

        var nextVersion = _store.DocumentVersions.Where(v => v.DocumentId == documentId).Max(v => v.VersionNumber) + 1;
        var ver = new DocumentVersion
        {
            DocumentId = documentId,
            VersionNumber = nextVersion,
            ObjectKey = stored.ObjectKey,
            FileName = fileName,
            MimeType = mimeType,
            SizeBytes = stored.SizeBytes,
            Sha256Hash = stored.Sha256Hash,
            ScanStatus = stored.ScanStatus,
            ExtractedText = Encoding.UTF8.GetString(contentBytes),
            CreatedByStaffId = actorStaffId,
            ChangeNote = changeNote
        };
        _store.DocumentVersions.Add(ver);
        doc.UpdatedAt = DateTimeOffset.UtcNow;
        doc.CheckedOutByStaffId = null;

        _audit.Record(actorStaffId, null, "DOCUMENT_VERSION_CREATED", "Document", doc.Id.ToString(),
            AuditResult.Success, $"Checked in v{nextVersion}: {changeNote}", nextVersion);
        return ver;
    }

    /// <summary>Read document with mandatory Section 8.1 RBAC+ABAC policy check (AT-02, AT-11).</summary>
    public (Document Document, DocumentVersion Version, byte[]? Content) AccessDocument(
        Guid documentId,
        AccessContext ctx)
    {
        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");

        var decision = _policy.EvaluateDocumentAccess(ctx, doc);
        _audit.Record(ctx.StaffId, null, $"DOCUMENT_{ctx.RequestedAction}", "Document", doc.Id.ToString(),
            decision.Allowed ? AuditResult.Allow : AuditResult.Deny, decision.Reason);

        if (!decision.Allowed)
        {
            throw new UnauthorizedAccessException(decision.Reason);
        }

        var latest = _store.DocumentVersions
            .Where(v => v.DocumentId == doc.Id)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var bytes = decision.ContentVisible ? _objectStore.Retrieve(latest.ObjectKey) : null;
        return (doc, latest, bytes);
    }

    /// <summary>HR-03 / Section 8.2: Issue purposeful, time-bounded AccessGrant (e.g. CS review window or break-glass).</summary>
    public AccessGrant GrantPurposefulAccess(
        string resourceType,
        Guid resourceId,
        Guid granteeStaffId,
        Guid grantedByStaffId,
        string purpose,
        TimeSpan duration,
        bool isBreakGlass = false,
        params string[] permissions)
    {
        if (string.IsNullOrWhiteSpace(purpose))
        {
            throw new InvalidOperationException("Documented purpose is mandatory for access grants (HR-03/Section 8.2).");
        }

        var grant = new AccessGrant
        {
            ResourceType = resourceType,
            ResourceId = resourceId,
            GranteeStaffId = granteeStaffId,
            GrantedByStaffId = grantedByStaffId,
            Purpose = purpose,
            IsBreakGlass = isBreakGlass,
            StartsAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.Add(duration)
        };
        if (permissions.Length > 0)
        {
            grant.Permissions.Clear();
            foreach (var p in permissions) grant.Permissions.Add(p);
        }

        _store.AccessGrants.Add(grant);
        _audit.Record(grantedByStaffId, null,
            isBreakGlass ? "BREAK_GLASS_ACCESS_GRANTED" : "PURPOSEFUL_ACCESS_GRANTED",
            resourceType, resourceId.ToString(), AuditResult.Success,
            $"Granted to {granteeStaffId} until {grant.ExpiresAt:O}. Purpose: {purpose}");
        return grant;
    }

    /// <summary>AT-08 / REC-04: Formally declare final document as an immutable authoritative Record.</summary>
    public RecordDeclaration DeclareRecord(Guid documentId, Guid retentionRuleId, Guid actorStaffId)
    {
        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");
        if (doc.IsDeclaredRecord)
        {
            throw new InvalidOperationException("Document is already declared as an immutable record.");
        }

        var rule = _store.RetentionRules.FirstOrDefault(r => r.Id == retentionRuleId)
            ?? throw new InvalidOperationException("Retention rule not found.");

        var latestVersion = _store.DocumentVersions
            .Where(v => v.DocumentId == doc.Id)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var declaration = new RecordDeclaration
        {
            DocumentId = doc.Id,
            DeclaredVersionId = latestVersion.Id,
            RecordReference = $"REC-{doc.DocumentReference}",
            DeclaredByStaffId = actorStaffId,
            IntegritySha256 = latestVersion.Sha256Hash,
            RetentionRuleId = rule.Id,
            RetentionDueAt = DateTimeOffset.UtcNow.AddYears(rule.ActiveYears + rule.SemiActiveYears),
            CustodianUnitId = doc.OwningUnitId
        };

        doc.IsDeclaredRecord = true;
        doc.IsLocked = true;
        doc.LifecycleState = DocumentLifecycleState.DeclaredRecord;

        _store.RecordDeclarations.Add(declaration);
        _audit.Record(actorStaffId, null, "RECORD_DECLARED", "RecordDeclaration", declaration.Id.ToString(),
            AuditResult.Success, $"Declared immutable record {declaration.RecordReference} with retention {rule.Code}");
        return declaration;
    }

    /// <summary>GOV-02 / AT-08: Place Legal Hold blocking any deletion or disposal.</summary>
    public LegalHold PlaceLegalHold(
        string targetType,
        Guid targetId,
        LegalHoldAuthority authorityType,
        string reason,
        Guid actorStaffId)
    {
        var hold = new LegalHold
        {
            HoldReference = $"LH-{DateTimeOffset.UtcNow.Year}-{_store.LegalHolds.Count + 1:D4}",
            TargetType = targetType,
            TargetId = targetId,
            AuthorityType = authorityType,
            Reason = reason,
            PlacedByStaffId = actorStaffId,
            IsActive = true
        };
        _store.LegalHolds.Add(hold);
        _audit.Record(actorStaffId, null, "LEGAL_HOLD_PLACED", targetType, targetId.ToString(),
            AuditResult.Success, $"Placed legal hold {hold.HoldReference} ({authorityType}): {reason}");
        return hold;
    }

    public void ReleaseLegalHold(Guid legalHoldId, Guid actorStaffId, string reason)
    {
        var hold = _store.LegalHolds.FirstOrDefault(h => h.Id == legalHoldId)
            ?? throw new InvalidOperationException("Legal hold not found.");
        hold.IsActive = false;
        hold.ReleasedByStaffId = actorStaffId;
        hold.ReleasedAt = DateTimeOffset.UtcNow;

        _audit.Record(actorStaffId, null, "LEGAL_HOLD_RELEASED", hold.TargetType, hold.TargetId.ToString(),
            AuditResult.Success, $"Released hold {hold.HoldReference}: {reason}");
    }

    /// <summary>
    /// GOV-01, GOV-02 & AT-08: Execute authorized disposition ONLY when no legal hold is active
    /// and dual-control (proposer != approver) is satisfied.
    /// </summary>
    public DisposalAuthority ExecuteAuthorizedDisposition(
        Guid recordDeclarationId,
        DisposalAction action,
        string appraisalNotes,
        Guid proposedByStaffId,
        Guid approvedByStaffId)
    {
        if (proposedByStaffId == approvedByStaffId)
        {
            _audit.Record(approvedByStaffId, null, "DISPOSAL_DENIED_DUAL_CONTROL", "RecordDeclaration",
                recordDeclarationId.ToString(), AuditResult.Deny, "Dual control violated: proposer cannot self-approve disposal.");
            throw new InvalidOperationException("Dual control required: disposal approver must differ from proposer (Section 10).");
        }

        var declaration = _store.RecordDeclarations.FirstOrDefault(r => r.Id == recordDeclarationId)
            ?? throw new InvalidOperationException("Record declaration not found.");
        var doc = _store.Documents.First(d => d.Id == declaration.DocumentId);

        var activeHold = _store.LegalHolds.FirstOrDefault(h =>
            h.IsActive &&
            ((h.TargetType == "DOCUMENT" && h.TargetId == doc.Id) ||
             (h.TargetType == "CASE_FILE" && h.TargetId == doc.CaseFileId)));

        if (activeHold is not null)
        {
            _audit.Record(approvedByStaffId, null, "DISPOSAL_BLOCKED_LEGAL_HOLD", "RecordDeclaration",
                declaration.Id.ToString(), AuditResult.Deny,
                $"Blocked by active Legal Hold {activeHold.HoldReference} ({activeHold.AuthorityType}).");
            throw new InvalidOperationException($"Disposition blocked by active Legal Hold {activeHold.HoldReference}.");
        }

        var cert = new DisposalAuthority
        {
            CertificateNumber = $"DISP-{DateTimeOffset.UtcNow.Year}-{_store.DisposalAuthorities.Count + 1:D5}",
            RecordDeclarationId = declaration.Id,
            Action = action,
            AppraisalNotes = appraisalNotes,
            ProposedByStaffId = proposedByStaffId,
            ApprovedByStaffId = approvedByStaffId,
            PreservationDigest = declaration.IntegritySha256
        };

        declaration.IsDisposed = true;
        doc.LifecycleState = action == DisposalAction.ArchivalTransfer
            ? DocumentLifecycleState.Archived
            : DocumentLifecycleState.Disposed;

        _store.DisposalAuthorities.Add(cert);
        _audit.Record(approvedByStaffId, null, "RECORD_DISPOSED_AUTHORIZED", "DisposalAuthority", cert.Id.ToString(),
            AuditResult.Success, $"Issued disposition certificate {cert.CertificateNumber} ({action}) for {declaration.RecordReference}");
        return cert;
    }

    /// <summary>
    /// AT-13, PDF-05 & GOV-03: Produce permanently redacted derivative copy & ATI release log
    /// while preserving original master intact.
    /// </summary>
    public (Document RedactedDerivative, Dispatch ReleaseRecord) CreateRedactedExternalRelease(
        Guid sourceDocumentId,
        IEnumerable<string> termsToPermanentlyRedact,
        string addressee,
        DispatchChannel channel,
        Guid actorStaffId)
    {
        var sourceDoc = _store.Documents.FirstOrDefault(d => d.Id == sourceDocumentId)
            ?? throw new InvalidOperationException("Source document not found.");
        var sourceVersion = _store.DocumentVersions
            .Where(v => v.DocumentId == sourceDocumentId)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var originalBytes = _objectStore.Retrieve(sourceVersion.ObjectKey)
            ?? throw new InvalidOperationException("Original binary missing from object store.");
        var text = Encoding.UTF8.GetString(originalBytes);

        // Permanent text removal (not mere visual black box overlay - PDF-05)
        foreach (var term in termsToPermanentlyRedact.Where(t => !string.IsNullOrWhiteSpace(t)))
        {
            text = text.Replace(term, "[REDACTED-ATI-2016]", StringComparison.OrdinalIgnoreCase);
        }

        var redactedBytes = Encoding.UTF8.GetBytes(text);
        var stored = _objectStore.StoreWithMalwareCheck($"REDACTED-{sourceVersion.FileName}", "text/plain", redactedBytes);

        var publicClass = _store.Classifications.First(c => c.SensitivityLevel == SensitivityLevel.Public);
        var derivative = new Document
        {
            DocumentReference = $"{sourceDoc.DocumentReference}/ATI-REL",
            CaseFileId = sourceDoc.CaseFileId,
            VolumeId = sourceDoc.VolumeId,
            Title = $"[REDACTED RELEASE] {sourceDoc.Title}",
            SafeCoverTitle = $"Public ATI Release for {sourceDoc.DocumentReference}",
            DocumentType = "REDACTED_EXTERNAL_RELEASE",
            ClassificationId = publicClass.Id,
            SensitivityLevel = SensitivityLevel.Public,
            IsSealed = false,
            OwningUnitId = sourceDoc.OwningUnitId,
            CreatedByStaffId = actorStaffId,
            SourceDocumentId = sourceDoc.Id,
            IsRedactedDerivative = true,
            LifecycleState = DocumentLifecycleState.DispatchedRecorded
        };
        _store.Documents.Add(derivative);

        var derivativeVer = new DocumentVersion
        {
            DocumentId = derivative.Id,
            VersionNumber = 1,
            ObjectKey = stored.ObjectKey,
            FileName = $"REDACTED-{sourceVersion.FileName}",
            MimeType = "text/plain",
            SizeBytes = stored.SizeBytes,
            Sha256Hash = stored.Sha256Hash,
            ExtractedText = text,
            CreatedByStaffId = actorStaffId,
            ChangeNote = "Permanently redacted derivative created under Access to Information Act 2016 (GOV-03)"
        };
        _store.DocumentVersions.Add(derivativeVer);

        var release = new Dispatch
        {
            DispatchReference = $"ATI-DISP-{DateTimeOffset.UtcNow.Year}-{_store.Dispatches.Count + 1:D5}",
            CaseFileId = sourceDoc.CaseFileId,
            DocumentId = derivative.Id,
            DocumentVersionId = derivativeVer.Id,
            Channel = channel,
            Addressee = addressee,
            DispatchingStaffId = actorStaffId,
            IsExternalRelease = true,
            DeliveryProof = $"Redacted derivative SHA-256: {derivativeVer.Sha256Hash}"
        };
        _store.Dispatches.Add(release);

        _audit.Record(actorStaffId, null, "REDACTED_EXTERNAL_RELEASE", "Dispatch", release.Id.ToString(),
            AuditResult.Success, $"Released permanently redacted derivative of {sourceDoc.DocumentReference} to {addressee}; master intact.");
        return (derivative, release);
    }

    /// <summary>AT-10 & Section 14: Reconcile legacy batch import with file count, checksum, metadata & scan QA.</summary>
    public BulkMigrationReport RunBulkLegacyMigration(
        Guid targetCaseFileId,
        IReadOnlyList<LegacyMigrationItem> items,
        Guid actorStaffId)
    {
        var exceptions = new List<string>();
        var importedIds = new List<Guid>();
        double qaTotal = 0;

        foreach (var item in items)
        {
            var actualSha = _objectStore.ComputeSha256(item.ContentBytes);
            if (!string.Equals(actualSha, item.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                exceptions.Add($"{item.LegacyReference}: SHA-256 checksum mismatch (expected {item.ExpectedSha256[..10]}, got {actualSha[..10]}).");
                continue;
            }

            if (item.ScanQaScore < 98.0)
            {
                exceptions.Add($"{item.LegacyReference}: Scan QA score {item.ScanQaScore:F1}% below 98% pilot standard (Section 13).");
                continue;
            }

            try
            {
                var (doc, ver) = UploadDocument(
                    targetCaseFileId, item.Title, "MIGRATED_LEGACY_RECORD",
                    item.FileName, item.MimeType, item.ContentBytes, actorStaffId,
                    forceSealed: item.SensitivityLevel == SensitivityLevel.SealedHr);
                ver.OcrQualityScore = item.ScanQaScore;
                importedIds.Add(doc.Id);
                qaTotal += item.ScanQaScore;
            }
            catch (Exception ex)
            {
                exceptions.Add($"{item.LegacyReference}: {ex.Message}");
            }
        }

        var avgQa = importedIds.Count > 0 ? qaTotal / importedIds.Count : 0;
        var report = new BulkMigrationReport(
            items.Count,
            importedIds.Count,
            exceptions.Count,
            avgQa,
            avgQa >= 98.0 && importedIds.Count > 0,
            exceptions,
            importedIds);

        _audit.Record(actorStaffId, null, "BULK_MIGRATION_RECONCILED", "CaseFile", targetCaseFileId.ToString(),
            AuditResult.Success, $"Migrated {report.ImportedCount}/{report.TotalSubmitted} files; avg QA={avgQa:F2}%; exceptions={exceptions.Count}");
        return report;
    }
}

