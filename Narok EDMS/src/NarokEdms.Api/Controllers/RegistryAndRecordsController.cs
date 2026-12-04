using System.Text;
using Microsoft.AspNetCore.Mvc;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Policy;
using NarokEdms.Application.Services;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class RegistryAndRecordsController : ControllerBase
{
    private readonly IEdmsStore _store;
    private readonly RegistryService _registry;
    private readonly RecordsService _records;
    private readonly AccessControlEngine _policy;

    public RegistryAndRecordsController(
        IEdmsStore store,
        RegistryService registry,
        RecordsService records,
        AccessControlEngine policy)
    {
        _store = store;
        _registry = registry;
        _records = records;
        _policy = policy;
    }

    public sealed record RegisterIncomingDto(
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
        string ContentText,
        Guid CapturedByStaffId);

    public sealed record DeclareRecordDto(Guid RetentionRuleId, Guid ActorStaffId);
    public sealed record LegalHoldDto(string TargetType, Guid TargetId, LegalHoldAuthority AuthorityType, string Reason, Guid ActorStaffId);
    public sealed record DisposeRecordDto(DisposalAction Action, string AppraisalNotes, Guid ProposedByStaffId, Guid ApprovedByStaffId);
    public sealed record RedactedReleaseDto(List<string> TermsToRedact, string Addressee, DispatchChannel Channel, Guid ActorStaffId);

    [HttpPost("registry/incoming")]
    public IActionResult RegisterIncoming([FromBody] RegisterIncomingDto dto)
    {
        try
        {
            var receipt = _registry.RegisterIncoming(new IncomingCorrespondenceRequest(
                dto.RegistryId, dto.OwningUnitId, dto.Channel, dto.Sender, dto.Recipient,
                dto.Subject, dto.OriginalReference, dto.SensitivityLevel, dto.SealAttachments,
                dto.Priority, dto.FileName, "text/plain", Encoding.UTF8.GetBytes(dto.ContentText),
                dto.ContentText, dto.CapturedByStaffId));
            return Ok(receipt);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("public/track/{trackingCode}")]
    public IActionResult TrackPublic(string trackingCode)
    {
        var result = _registry.LookupPublicTracking(trackingCode);
        return result is null ? NotFound(new { error = "Tracking code not found." }) : Ok(result);
    }

    [HttpGet("records/case-files")]
    public IActionResult GetCaseFiles([FromQuery] Guid actorStaffId, [FromQuery] bool mfaVerified = false)
    {
        // Full ABAC + RBAC security-trimmed case listing (AT-02 / AT-11)
        var now = DateTimeOffset.UtcNow;
        var staff = _store.StaffIdentities.FirstOrDefault(s => s.Id == actorStaffId && s.IsActive);
        if (staff is null) return Unauthorized(new { error = "Active staff identity required." });

        var effectivePositions = _policy.GetEffectivePositionIds(actorStaffId, now);
        var effectiveUnits = _policy.GetEffectiveUnitIds(actorStaffId, effectivePositions, now);

        var list = _store.CaseFiles.Where(cf =>
        {
            if (!cf.IsSealedCompartment) return true;
            if (!mfaVerified) return false;

            var isHrOwner = staff.Roles.Contains(SystemRole.HrPensionsOfficer) && effectiveUnits.Contains(cf.OwningUnitId);
            var hasGrant = _store.AccessGrants.Any(g =>
                g.GranteeStaffId == actorStaffId && g.IsActiveAt(now) &&
                g.ResourceType == "CASE_FILE" && g.ResourceId == cf.Id);
            return isHrOwner || hasGrant;
        }).ToList();

        return Ok(list);
    }

    [HttpGet("records/documents/{documentId:guid}")]
    public IActionResult AccessDocument(
        Guid documentId,
        [FromQuery] Guid actorStaffId,
        [FromQuery] bool mfaVerified = false,
        [FromQuery] bool isMobile = false)
    {
        try
        {
            var (doc, ver, content) = _records.AccessDocument(
                documentId, new AccessContext(actorStaffId, "VIEW_CONTENT", mfaVerified, isMobile));

            return Ok(new
            {
                doc.Id,
                doc.DocumentReference,
                doc.Title,
                doc.SensitivityLevel,
                doc.IsSealed,
                doc.IsDeclaredRecord,
                doc.LifecycleState,
                Version = ver.VersionNumber,
                ver.Sha256Hash,
                ver.FileName,
                ContentPreview = content is not null ? Encoding.UTF8.GetString(content) : "[CONTENT WITHHELD]"
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("records/retention-rules")]
    public IActionResult GetRetentionRules() => Ok(_store.RetentionRules);

    [HttpPost("records/documents/{documentId:guid}/declare")]
    public IActionResult DeclareRecord(Guid documentId, [FromBody] DeclareRecordDto dto)
    {
        try
        {
            return Ok(_records.DeclareRecord(documentId, dto.RetentionRuleId, dto.ActorStaffId));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("records/legal-holds")]
    public IActionResult PlaceLegalHold([FromBody] LegalHoldDto dto) =>
        Ok(_records.PlaceLegalHold(dto.TargetType, dto.TargetId, dto.AuthorityType, dto.Reason, dto.ActorStaffId));

    [HttpPost("records/declarations/{declarationId:guid}/dispose")]
    public IActionResult DisposeRecord(Guid declarationId, [FromBody] DisposeRecordDto dto)
    {
        try
        {
            return Ok(_records.ExecuteAuthorizedDisposition(
                declarationId, dto.Action, dto.AppraisalNotes, dto.ProposedByStaffId, dto.ApprovedByStaffId));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("records/documents/{documentId:guid}/redacted-release")]
    public IActionResult RedactedRelease(Guid documentId, [FromBody] RedactedReleaseDto dto)
    {
        try
        {
            var (derivative, release) = _records.CreateRedactedExternalRelease(
                documentId, dto.TermsToRedact, dto.Addressee, dto.Channel, dto.ActorStaffId);
            return Ok(new { Derivative = derivative, Release = release });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}

