using Microsoft.AspNetCore.Mvc;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Services;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Api.Controllers;

[ApiController]
[Route("api/v1/organization")]
public sealed class OrganizationController : ControllerBase
{
    private readonly IEdmsStore _store;
    private readonly OrganizationService _orgService;

    public OrganizationController(IEdmsStore store, OrganizationService orgService)
    {
        _store = store;
        _orgService = orgService;
    }

    public sealed record CreateUnitDto(Guid? ParentId, OrgUnitType UnitType, string Code, string Name, string OfficeLocation, Guid ActorStaffId);
    public sealed record RestructureUnitDto(Guid? NewParentId, string? NewName, string Reason, Guid ActorStaffId);
    public sealed record CreateDelegationDto(Guid DelegatorStaffId, Guid DelegateStaffId, Guid PositionId, string Reason, DateTimeOffset StartsAt, DateTimeOffset ExpiresAt, Guid ApprovedByStaffId);

    [HttpGet("units")]
    public IActionResult GetUnits()
    {
        var list = _store.OrganizationUnits.Select(u => new
        {
            u.Id,
            u.ParentId,
            u.UnitType,
            u.Code,
            u.Name,
            u.OfficeLocation,
            u.Status,
            Depth = _orgService.GetUnitDepth(u.Id),
            u.ChangeHistory
        });
        return Ok(list);
    }

    [HttpPost("units")]
    public IActionResult CreateUnit([FromBody] CreateUnitDto dto)
    {
        try
        {
            var unit = _orgService.CreateUnit(dto.ParentId, dto.UnitType, dto.Code, dto.Name, dto.OfficeLocation, dto.ActorStaffId);
            return CreatedAtAction(nameof(GetUnits), new { id = unit.Id }, unit);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPut("units/{unitId:guid}/restructure")]
    public IActionResult RestructureUnit(Guid unitId, [FromBody] RestructureUnitDto dto)
    {
        try
        {
            var unit = _orgService.MoveAndRenameUnit(unitId, dto.NewParentId, dto.NewName, dto.Reason, dto.ActorStaffId);
            return Ok(unit);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("staff")]
    public IActionResult GetStaff() => Ok(_store.StaffIdentities);

    [HttpGet("positions")]
    public IActionResult GetPositions() => Ok(_store.Positions);

    [HttpGet("registries")]
    public IActionResult GetRegistries() => Ok(_store.Registries);

    [HttpGet("delegations")]
    public IActionResult GetDelegations() => Ok(_store.Delegations);

    [HttpPost("delegations")]
    public IActionResult CreateDelegation([FromBody] CreateDelegationDto dto)
    {
        try
        {
            var del = _orgService.CreateDelegation(
                dto.DelegatorStaffId, dto.DelegateStaffId, dto.PositionId,
                dto.Reason, dto.StartsAt, dto.ExpiresAt, dto.ApprovedByStaffId);
            return Ok(del);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}

