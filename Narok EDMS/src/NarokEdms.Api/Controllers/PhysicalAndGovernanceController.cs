using Microsoft.AspNetCore.Mvc;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Services;

namespace NarokEdms.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class PhysicalAndGovernanceController : ControllerBase
{
    private readonly IEdmsStore _store;
    private readonly PhysicalFileService _physical;
    private readonly SearchAndAnalyticsService _search;
    private readonly AuditService _audit;

    public PhysicalAndGovernanceController(
        IEdmsStore store,
        PhysicalFileService physical,
        SearchAndAnalyticsService search,
        AuditService audit)
    {
        _store = store;
        _physical = physical;
        _search = search;
        _audit = audit;
    }

    public sealed record RegisterPhysicalDto(Guid? CaseFileId, string PaperReference, string Building, string Room, string Shelf, string Box, Guid CustodianPositionId, Guid ActorStaffId);
    public sealed record CheckoutPhysicalDto(Guid CustodianStaffId, Guid BorrowerStaffId, string DestinationLocation, DateTimeOffset DueAt, string Notes);
    public sealed record ReturnPhysicalDto(Guid ReceivedByCustodianStaffId, string Notes);

    [HttpGet("physical/assets")]
    public IActionResult ListPhysicalAssets() => Ok(_store.PhysicalAssets);

    [HttpPost("physical/assets")]
    public IActionResult RegisterPhysical([FromBody] RegisterPhysicalDto dto) =>
        Ok(_physical.RegisterPhysicalAsset(dto.CaseFileId, dto.PaperReference, dto.Building, dto.Room, dto.Shelf, dto.Box, dto.CustodianPositionId, dto.ActorStaffId));

    [HttpPost("physical/{barcode}/checkout")]
    public IActionResult Checkout(string barcode, [FromBody] CheckoutPhysicalDto dto)
    {
        try
        {
            return Ok(_physical.CheckoutByBarcode(barcode, dto.CustodianStaffId, dto.BorrowerStaffId, dto.DestinationLocation, dto.DueAt, dto.Notes));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("physical/{barcode}/return")]
    public IActionResult ReturnAsset(string barcode, [FromBody] ReturnPhysicalDto dto)
    {
        try
        {
            return Ok(_physical.ReturnByBarcode(barcode, dto.ReceivedByCustodianStaffId, dto.Notes));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("physical/{barcode}/history")]
    public IActionResult History(string barcode) => Ok(_physical.GetCustodyHistory(barcode));

    [HttpGet("search")]
    public IActionResult Search([FromQuery] string q, [FromQuery] Guid actorStaffId, [FromQuery] bool mfaVerified = false) =>
        Ok(_search.Search(q ?? string.Empty, actorStaffId, mfaVerified));

    [HttpGet("analytics/dashboard")]
    public IActionResult Dashboard() => Ok(_search.GetDashboardSummary());

    [HttpGet("audit/events")]
    public IActionResult AuditEvents([FromQuery] int limit = 100) => Ok(_audit.GetRecent(limit));

    [HttpGet("audit/verify-chain")]
    public IActionResult VerifyAuditChain() => Ok(_audit.VerifyChainIntegrity());

    [HttpGet("dr/backup-snapshot")]
    public IActionResult ExportBackup() =>
        Content(_store.ExportBackupSnapshotJson(), "application/json");
}

