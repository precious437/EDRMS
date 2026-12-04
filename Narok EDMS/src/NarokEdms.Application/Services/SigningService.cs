using System.Security.Cryptography;
using System.Text;
using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

public sealed record PublicSignatureVerificationResponse(
    bool Found,
    bool SignatureValid,
    bool IntegrityIntact,
    string SignerTitle,
    string CertificateIssuer,
    DateTimeOffset? SignedAt,
    string DocumentSha256,
    string StatusMessage);

/// <summary>
/// Electronic Approvals, Verifiable Stamps & Certificate-Based Digital Signatures (GovCA/NPKI).
/// Satisfies TOR Section 6.7, Section 9, AT-05, and AT-06.
/// </summary>
public sealed class SigningService
{
    private readonly IEdmsStore _store;
    private readonly IObjectStore _objectStore;
    private readonly IPkiTrustProvider _pki;
    private readonly AuditService _audit;

    public SigningService(
        IEdmsStore store,
        IObjectStore objectStore,
        IPkiTrustProvider pki,
        AuditService audit)
    {
        _store = store;
        _objectStore = objectStore;
        _pki = pki;
        _audit = audit;
    }

    /// <summary>
    /// SIG-01 / AT-05: Record internal workflow Approval (explicitly NOT a cryptographic signature).
    /// Delegated business approvals are recorded in the delegate's own name (Section 8.2).
    /// </summary>
    public Approval RecordInternalApproval(
        Guid documentId,
        Guid approverStaffId,
        Guid approverPositionId,
        ApprovalDecision decision,
        string comments,
        Guid? delegationId = null)
    {
        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");
        var latestVer = _store.DocumentVersions
            .Where(v => v.DocumentId == documentId)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var approval = new Approval
        {
            DocumentId = doc.Id,
            DocumentVersionId = latestVer.Id,
            ApproverStaffId = approverStaffId,
            ApproverPositionId = approverPositionId,
            DelegationId = delegationId,
            Decision = decision,
            Comments = comments
        };

        if (decision == ApprovalDecision.Approved)
        {
            doc.LifecycleState = DocumentLifecycleState.ApprovedForSignature;
        }

        _store.Approvals.Add(approval);
        _audit.Record(approverStaffId, approverPositionId, "INTERNAL_APPROVAL_RECORDED", "Approval",
            approval.Id.ToString(), AuditResult.Success,
            $"Recorded internal workflow {decision} on {doc.DocumentReference} (distinct from PKI signature).");
        return approval;
    }

    /// <summary>SIG-05 & SIG-06: Apply official stamp backed by verifiable authorization hash.</summary>
    public Stamp ApplyVerifiableStamp(
        Guid documentId,
        StampType stampType,
        Guid actorStaffId,
        Guid actorPositionId,
        string referenceOverprint)
    {
        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");
        var latestVer = _store.DocumentVersions
            .Where(v => v.DocumentId == documentId)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var authPayload = $"{doc.Id}|{latestVer.Sha256Hash}|{stampType}|{actorStaffId}|{actorPositionId}|{referenceOverprint}";
        var authHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(authPayload))).ToLowerInvariant();

        var stamp = new Stamp
        {
            DocumentId = doc.Id,
            DocumentVersionId = latestVer.Id,
            StampType = stampType,
            AppliedByStaffId = actorStaffId,
            AppliedPositionId = actorPositionId,
            AuthorizationHash = authHash,
            ReferenceOverprint = referenceOverprint
        };

        _store.Stamps.Add(stamp);
        _audit.Record(actorStaffId, actorPositionId, "VERIFIABLE_STAMP_APPLIED", "Stamp", stamp.Id.ToString(),
            AuditResult.Success, $"Applied {stampType} stamp ({referenceOverprint}) with auth hash {authHash[..12]}...");
        return stamp;
    }

    /// <summary>
    /// SIG-02, SIG-03, SIG-04 & AT-05: Execute certificate-based digital signature via GovCA/NPKI adapter.
    /// Enforces signer MFA and prohibits impersonated delegated signing keys (Section 4 & 8.2).
    /// </summary>
    public Signature SignWithCertificate(
        Guid documentId,
        Guid signerStaffId,
        Guid signerPositionId,
        bool mfaVerified,
        bool isActingAsDelegatedKey = false,
        Guid? workflowInstanceId = null)
    {
        if (isActingAsDelegatedKey)
        {
            _audit.Record(signerStaffId, signerPositionId, "IMPERSONATED_SIGNING_BLOCKED", "Document",
                documentId.ToString(), AuditResult.Deny, "Delegation never permits use of another officer's cryptographic signing key (Section 4 & 8.2).");
            throw new UnauthorizedAccessException("Personal cryptographic signing keys can never be delegated or impersonated.");
        }

        if (!mfaVerified)
        {
            _audit.Record(signerStaffId, signerPositionId, "SIGNING_DENIED_NO_MFA", "Document",
                documentId.ToString(), AuditResult.Deny, "Signer-specific MFA verification required (SIG-04).");
            throw new UnauthorizedAccessException("Signer-specific MFA verification is mandatory for certificate-based signing.");
        }

        var doc = _store.Documents.FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("Document not found.");
        var signer = _store.StaffIdentities.FirstOrDefault(s => s.Id == signerStaffId)
            ?? throw new InvalidOperationException("Signer identity not found.");
        var position = _store.Positions.FirstOrDefault(p => p.Id == signerPositionId)
            ?? throw new InvalidOperationException("Signer position not found.");

        var latestVer = _store.DocumentVersions
            .Where(v => v.DocumentId == documentId)
            .OrderByDescending(v => v.VersionNumber)
            .First();

        var pkiResult = _pki.SignDigest(signer, position, latestVer.Sha256Hash, mfaVerified);
        var order = _store.Signatures.Count(s => s.DocumentId == documentId) + 1;

        var signature = new Signature
        {
            DocumentId = doc.Id,
            DocumentVersionId = latestVer.Id,
            SignerStaffId = signer.Id,
            SignerPositionId = position.Id,
            SignerPositionCode = position.Code,
            SignerRoleTitle = position.Title,
            SignatureLevel = SignatureLevel.AdvancedCertificatePki,
            SigningOrder = order,
            DocumentSha256 = latestVer.Sha256Hash,
            SignatureValue = pkiResult.SignatureValue,
            SignerPublicKeyPem = pkiResult.SignerPublicKeyPem,
            CertificateSerial = pkiResult.CertificateSerial,
            CertificateIssuer = pkiResult.CertificateIssuer,
            RevocationStatus = pkiResult.RevocationStatus,
            TrustedTimestamp = pkiResult.TrustedTimestamp,
            PublicVerificationCode = $"NCG-VERIFY-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}",
            MfaVerified = true,
            WorkflowInstanceId = workflowInstanceId
        };

        doc.LifecycleState = DocumentLifecycleState.FullySigned;
        _store.Signatures.Add(signature);

        _audit.Record(signer.Id, position.Id, "DOCUMENT_PKI_SIGNED", "Signature", signature.Id.ToString(),
            AuditResult.Success, $"PKI signed {doc.DocumentReference} via {pkiResult.CertificateIssuer}; cert {pkiResult.CertificateSerial}");
        return signature;
    }

    /// <summary>
    /// AT-06 & SIG-09: Independently verify a signed file's bytes against its cryptographic signature.
    /// Any post-signing byte modification immediately invalidates the signature.
    /// </summary>
    public PkiVerifyResult VerifySignedBytes(Guid signatureId, byte[] candidateFileBytes)
    {
        var sig = _store.Signatures.FirstOrDefault(s => s.Id == signatureId)
            ?? throw new InvalidOperationException("Signature record not found.");
        var currentHash = _objectStore.ComputeSha256(candidateFileBytes);
        var result = _pki.VerifySignature(sig, currentHash);

        _audit.Record(null, null, "SIGNATURE_VERIFICATION", "Signature", sig.Id.ToString(),
            result.IsValid ? AuditResult.Success : AuditResult.Failure, result.StatusMessage);
        return result;
    }

    /// <summary>
    /// SIG-08: Public-safe QR/Verification endpoint that checks document hash & signature validity
    /// WITHOUT revealing any confidential document title or content.
    /// </summary>
    public PublicSignatureVerificationResponse VerifyPublicCode(string verificationCode, string? suppliedSha256 = null)
    {
        var sig = _store.Signatures.FirstOrDefault(s =>
            string.Equals(s.PublicVerificationCode, verificationCode, StringComparison.OrdinalIgnoreCase));

        if (sig is null)
        {
            return new PublicSignatureVerificationResponse(
                false, false, false, string.Empty, string.Empty, null, string.Empty,
                "Verification code not found.");
        }

        var hashToCheck = string.IsNullOrWhiteSpace(suppliedSha256) ? sig.DocumentSha256 : suppliedSha256.Trim().ToLowerInvariant();
        var verification = _pki.VerifySignature(sig, hashToCheck);

        return new PublicSignatureVerificationResponse(
            true,
            verification.IsValid,
            verification.DigestMatches,
            sig.SignerRoleTitle,
            sig.CertificateIssuer,
            sig.TrustedTimestamp,
            sig.DocumentSha256,
            verification.StatusMessage);
    }
}

