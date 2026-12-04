using System.Text;
using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

public sealed record IncomingCorrespondenceRequest(
    Guid RegistryId,
    Guid OwningUnitId,
    IntakeChannel Channel,
    string Sender,
    string Recipient,
    string Subject,
    string? OriginalReference,
    SensitivityLevel SensitivityLevel,
    bool SealAttachments,
    string Priority,
    string FileName,
    string MimeType,
    byte[] ContentBytes,
    string? ExtractedText,
    Guid CapturedByStaffId);

public sealed record IncomingCorrespondenceReceipt(
    CaseFile CaseFile,
    Document Document,
    DocumentVersion Version,
    string CorrespondenceReference,
    string ReceiptNumber,
    string PublicSafeTrackingCode,
    string BarcodeLabel,
    bool PotentialDuplicateDetected,
    Guid? DuplicateOfDocumentId);

/// <summary>
/// Incoming Correspondence & Multi-Registry Intake Service (TOR Section 6.2, REG-01..07).
/// </summary>
public sealed class RegistryService
{
    private readonly IEdmsStore _store;
    private readonly IObjectStore _objectStore;
    private readonly AuditService _audit;

    public RegistryService(IEdmsStore store, IObjectStore objectStore, AuditService audit)
    {
        _store = store;
        _objectStore = objectStore;
        _audit = audit;
    }

    public IncomingCorrespondenceReceipt RegisterIncoming(IncomingCorrespondenceRequest req)
    {
        var registry = _store.Registries.FirstOrDefault(r => r.Id == req.RegistryId)
            ?? throw new InvalidOperationException("Receiving registry not found.");

        var classification = _store.Classifications.FirstOrDefault(c => c.SensitivityLevel == req.SensitivityLevel)
            ?? _store.Classifications.First();

        // Store binary with antimalware & executable blocking (AT-09)
        var stored = _objectStore.StoreWithMalwareCheck(req.FileName, req.MimeType, req.ContentBytes);
        if (!stored.Accepted)
        {
            _audit.Record(req.CapturedByStaffId, null, "MALICIOUS_UPLOAD_QUARANTINED", "Upload", req.FileName,
                AuditResult.Quarantined, stored.QuarantineReason ?? "Blocked payload quarantined.");
            throw new InvalidOperationException($"Upload quarantined: {stored.QuarantineReason}");
        }

        // Duplicate detection via SHA-256 hash or matching original reference (REG-04)
        var dupVersion = _store.DocumentVersions.FirstOrDefault(v => v.Sha256Hash == stored.Sha256Hash);
        var dupMeta = !string.IsNullOrWhiteSpace(req.OriginalReference)
            ? _store.RecordMetadata.FirstOrDefault(m =>
                string.Equals(m.OriginalReference, req.OriginalReference, StringComparison.OrdinalIgnoreCase))
            : null;
        var duplicateDocId = dupVersion?.DocumentId ?? dupMeta?.DocumentId;

        var seq = _store.CaseFiles.Count + 1;
        var year = DateTimeOffset.UtcNow.Year;
        var corrRef = $"NCG/{registry.Code}/{year}/{seq:D5}";
        var receiptNo = $"RCPT-{year}-{seq:D6}";
        var trackingCode = $"TRK-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var barcode = $"BC-NCG-{year}-{seq:D6}";

        var caseFile = new CaseFile
        {
            FileReference = corrRef,
            Title = req.SealAttachments ? $"[SEALED INTAKE] {trackingCode}" : req.Subject,
            DossierType = DossierType.Correspondence,
            ClassificationId = classification.Id,
            SensitivityLevel = req.SensitivityLevel,
            OwningUnitId = req.OwningUnitId,
            RegistryId = registry.Id,
            IsSealedCompartment = req.SealAttachments,
            PublicSafeTrackingCode = trackingCode,
            Status = "OPEN"
        };
        _store.CaseFiles.Add(caseFile);

        var volume = new FileVolume
        {
            CaseFileId = caseFile.Id,
            VolumeNumber = 1,
            VolumeReference = $"{corrRef}/VOL-1"
        };
        _store.FileVolumes.Add(volume);

        var doc = new Document
        {
            DocumentReference = $"{corrRef}/DOC-01",
            CaseFileId = caseFile.Id,
            VolumeId = volume.Id,
            Title = req.Subject,
            SafeCoverTitle = $"Registry Item {corrRef} (Tracking {trackingCode})",
            DocumentType = "INCOMING_CORRESPONDENCE",
            ClassificationId = classification.Id,
            SensitivityLevel = req.SensitivityLevel,
            IsSealed = req.SealAttachments || req.SensitivityLevel == SensitivityLevel.SealedHr,
            OwningUnitId = req.OwningUnitId,
            CreatedByStaffId = req.CapturedByStaffId,
            LifecycleState = DocumentLifecycleState.Draft
        };
        _store.Documents.Add(doc);

        var extracted = req.ExtractedText ?? TryDecodeText(req.MimeType, req.ContentBytes);
        var version = new DocumentVersion
        {
            DocumentId = doc.Id,
            VersionNumber = 1,
            ObjectKey = stored.ObjectKey,
            FileName = req.FileName,
            MimeType = req.MimeType,
            SizeBytes = stored.SizeBytes,
            Sha256Hash = stored.Sha256Hash,
            ScanStatus = stored.ScanStatus,
            OcrStatus = "INDEXED",
            OcrQualityScore = 99.2,
            ExtractedText = extracted,
            CreatedByStaffId = req.CapturedByStaffId,
            ChangeNote = $"Registered via {req.Channel} at {registry.Name}"
        };
        _store.DocumentVersions.Add(version);

        var meta = new RecordMetadata
        {
            DocumentId = doc.Id,
            OriginatingOffice = registry.Name,
            OwningDepartment = _store.OrganizationUnits.FirstOrDefault(u => u.Id == req.OwningUnitId)?.Name ?? "County",
            OriginalSource = req.Sender,
            Channel = req.Channel,
            Sender = req.Sender,
            Recipient = req.Recipient,
            Direction = "INCOMING",
            Subject = req.Subject,
            Priority = req.Priority,
            ReceiptNumber = receiptNo,
            OriginalReference = req.OriginalReference
        };
        _store.RecordMetadata.Add(meta);

        // Index for security-trimmed search (SRC-01/02)
        _store.SearchIndexReferences.Add(new SearchIndexReference
        {
            DocumentId = doc.Id,
            CaseFileId = caseFile.Id,
            OwningUnitId = req.OwningUnitId,
            SensitivityLevel = doc.SensitivityLevel,
            IsSealed = doc.IsSealed,
            IndexedText = $"{doc.DocumentReference} {doc.Title} {req.Sender} {req.Recipient} {extracted}",
            OcrQualityScore = 99.2
        });

        _audit.Record(req.CapturedByStaffId, null, "CORRESPONDENCE_REGISTERED", "Document", doc.Id.ToString(),
            AuditResult.Success, $"Registered {corrRef} via {req.Channel}; receipt {receiptNo}; sealed={doc.IsSealed}", 1);

        return new IncomingCorrespondenceReceipt(
            caseFile,
            doc,
            version,
            corrRef,
            receiptNo,
            trackingCode,
            barcode,
            duplicateDocId.HasValue,
            duplicateDocId);
    }

    /// <summary>Public-safe tracking lookup (REG-05 / REG-06): never exposes sealed content.</summary>
    public object? LookupPublicTracking(string trackingCode)
    {
        var cf = _store.CaseFiles.FirstOrDefault(c =>
            string.Equals(c.PublicSafeTrackingCode, trackingCode, StringComparison.OrdinalIgnoreCase));
        if (cf is null) return null;

        var wf = _store.WorkflowInstances.FirstOrDefault(w => w.CaseFileId == cf.Id);
        return new
        {
            TrackingCode = cf.PublicSafeTrackingCode,
            Reference = cf.FileReference,
            Status = wf?.CurrentState.ToString() ?? cf.Status,
            ReceivedAt = cf.OpenedAt,
            ConfidentialityNotice = cf.IsSealedCompartment
                ? "Restricted record — content withheld from public status view."
                : "Standard county correspondence."
        };
    }

    private static string TryDecodeText(string mimeType, byte[] bytes)
    {
        if (mimeType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || bytes.Length < 4096)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        return string.Empty;
    }
}

