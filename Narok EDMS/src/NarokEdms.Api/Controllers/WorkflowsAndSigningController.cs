using Microsoft.AspNetCore.Mvc;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Services;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class WorkflowsAndSigningController : ControllerBase
{
    private readonly IEdmsStore _store;
    private readonly WorkflowService _workflows;
    private readonly SigningService _signing;

    public WorkflowsAndSigningController(IEdmsStore store, WorkflowService workflows, SigningService signing)
    {
        _store = store;
        _workflows = workflows;
        _signing = signing;
    }

    public sealed record RegisterWorkflowDto(string Code, string Name, Guid? DepartmentUnitId, WorkflowMode Mode, List<WorkflowStageDefinition> Stages, Guid ActorStaffId);
    public sealed record StartWorkflowDto(string WorkflowCode, Guid CaseFileId, Guid? DocumentId, Guid StartedByStaffId, string Priority = "NORMAL");
    public sealed record SecretariatTriageDto(Guid SecretariatStaffId, string TriageNote);
    public sealed record ActOnTaskDto(Guid ActorStaffId, WorkflowAction Action, string Remarks, Guid? ExplicitNextPositionId = null);
    public sealed record ApproveDto(Guid ApproverStaffId, Guid ApproverPositionId, ApprovalDecision Decision, string Comments);
    public sealed record StampDto(StampType StampType, Guid ActorStaffId, Guid ActorPositionId, string ReferenceOverprint);
    public sealed record SignPkiDto(Guid SignerStaffId, Guid SignerPositionId, bool MfaVerified, Guid? WorkflowInstanceId = null);

    [HttpGet("workflows/definitions")]
    public IActionResult GetDefinitions() => Ok(_store.WorkflowDefinitions);

    [HttpPost("workflows/definitions")]
    public IActionResult RegisterDefinition([FromBody] RegisterWorkflowDto dto) =>
        Ok(_workflows.RegisterWorkflowDefinition(dto.Code, dto.Name, dto.DepartmentUnitId, dto.Mode, dto.Stages, dto.ActorStaffId));

    [HttpGet("workflows/instances")]
    public IActionResult GetInstances() => Ok(_store.WorkflowInstances);

    [HttpPost("workflows/start")]
    public IActionResult StartWorkflow([FromBody] StartWorkflowDto dto)
    {
        try
        {
            var (instance, task) = _workflows.StartWorkflow(dto.WorkflowCode, dto.CaseFileId, dto.DocumentId, dto.StartedByStaffId, dto.Priority);
            return Ok(new { Instance = instance, InitialTask = task });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("workflows/inbox/{staffId:guid}")]
    public IActionResult GetInbox(Guid staffId) => Ok(_workflows.GetInboxForStaff(staffId));

    [HttpGet("workflows/handoffs")]
    public IActionResult GetHandoffs() => Ok(_store.TaskDecisions.OrderByDescending(d => d.DecidedAt));

    [HttpPost("workflows/tasks/{taskId:guid}/secretariat-triage")]
    public IActionResult Triage(Guid taskId, [FromBody] SecretariatTriageDto dto)
    {
        try
        {
            return Ok(_workflows.SecretariatTriage(taskId, dto.SecretariatStaffId, dto.TriageNote));
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("workflows/tasks/{taskId:guid}/act")]
    public IActionResult ActOnTask(Guid taskId, [FromBody] ActOnTaskDto dto)
    {
        try
        {
            var (decision, nextTask) = _workflows.ActOnTask(taskId, dto.ActorStaffId, dto.Action, dto.Remarks, dto.ExplicitNextPositionId);
            return Ok(new { Decision = decision, NextTask = nextTask });
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("signing/{documentId:guid}/approve")]
    public IActionResult RecordApproval(Guid documentId, [FromBody] ApproveDto dto) =>
        Ok(_signing.RecordInternalApproval(documentId, dto.ApproverStaffId, dto.ApproverPositionId, dto.Decision, dto.Comments));

    [HttpPost("signing/{documentId:guid}/stamp")]
    public IActionResult ApplyStamp(Guid documentId, [FromBody] StampDto dto) =>
        Ok(_signing.ApplyVerifiableStamp(documentId, dto.StampType, dto.ActorStaffId, dto.ActorPositionId, dto.ReferenceOverprint));

    [HttpPost("signing/{documentId:guid}/pki-sign")]
    public IActionResult PkiSign(Guid documentId, [FromBody] SignPkiDto dto)
    {
        try
        {
            return Ok(_signing.SignWithCertificate(documentId, dto.SignerStaffId, dto.SignerPositionId, dto.MfaVerified, false, dto.WorkflowInstanceId));
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("signing/signatures")]
    public IActionResult ListSignatures() => Ok(_store.Signatures);

    [HttpGet("public/verify/{verificationCode}")]
    public IActionResult VerifyPublic(string verificationCode, [FromQuery] string? sha256 = null) =>
        Ok(_signing.VerifyPublicCode(verificationCode, sha256));
}

