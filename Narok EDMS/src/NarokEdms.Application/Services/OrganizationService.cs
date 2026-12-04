using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

/// <summary>
/// Arbitrary-depth OrganizationUnit tree, Position authorities, Staff transfers, and Delegations.
/// Satisfies TOR Section 4, ORG-01..06, AT-01 and AT-04.
/// </summary>
public sealed class OrganizationService
{
    private readonly IEdmsStore _store;
    private readonly AuditService _audit;

    public OrganizationService(IEdmsStore store, AuditService audit)
    {
        _store = store;
        _audit = audit;
    }

    public OrganizationUnit CreateUnit(
        Guid? parentId,
        OrgUnitType unitType,
        string code,
        string name,
        string officeLocation,
        Guid actorStaffId)
    {
        if (parentId.HasValue && _store.OrganizationUnits.All(u => u.Id != parentId.Value))
        {
            throw new InvalidOperationException($"Parent organization unit {parentId} not found.");
        }

        if (_store.OrganizationUnits.Any(u => string.Equals(u.Code, code, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Organization unit code '{code}' already exists.");
        }

        var unit = new OrganizationUnit
        {
            ParentId = parentId,
            UnitType = unitType,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            OfficeLocation = officeLocation.Trim(),
            Status = OrgUnitStatus.Active,
            EffectiveFrom = DateTimeOffset.UtcNow
        };
        unit.ChangeHistory.Add(new OrgUnitChangeEntry(
            DateTimeOffset.UtcNow, "CREATED", "-", $"{unit.Code}:{unit.Name}", actorStaffId, "Initial creation"));

        _store.OrganizationUnits.Add(unit);
        _audit.Record(actorStaffId, null, "ORG_UNIT_CREATE", "OrganizationUnit", unit.Id.ToString(),
            AuditResult.Success, $"Created unit {unit.Code} ({unit.UnitType}) under parent {parentId?.ToString() ?? "ROOT"}");
        return unit;
    }

    /// <summary>AT-01: Move or rename unit while retaining authority, positions and full change history.</summary>
    public OrganizationUnit MoveAndRenameUnit(
        Guid unitId,
        Guid? newParentId,
        string? newName,
        string reason,
        Guid actorStaffId)
    {
        var unit = _store.OrganizationUnits.FirstOrDefault(u => u.Id == unitId)
            ?? throw new InvalidOperationException("Organization unit not found.");

        if (newParentId.HasValue)
        {
            if (newParentId.Value == unitId || IsDescendant(newParentId.Value, unitId))
            {
                throw new InvalidOperationException("Cannot move an organization unit under itself or a descendant.");
            }

            var oldParent = unit.ParentId?.ToString() ?? "ROOT";
            unit.ParentId = newParentId;
            unit.ChangeHistory.Add(new OrgUnitChangeEntry(
                DateTimeOffset.UtcNow, "MOVED", oldParent, newParentId.Value.ToString(), actorStaffId, reason));
        }

        if (!string.IsNullOrWhiteSpace(newName) && !string.Equals(unit.Name, newName, StringComparison.Ordinal))
        {
            var oldName = unit.Name;
            unit.Name = newName.Trim();
            unit.ChangeHistory.Add(new OrgUnitChangeEntry(
                DateTimeOffset.UtcNow, "RENAMED", oldName, unit.Name, actorStaffId, reason));
        }

        _audit.Record(actorStaffId, null, "ORG_UNIT_RESTRUCTURE", "OrganizationUnit", unit.Id.ToString(),
            AuditResult.Success, $"Restructured unit {unit.Code}: {reason}");
        return unit;
    }

    public int GetUnitDepth(Guid unitId)
    {
        var depth = 0;
        var current = _store.OrganizationUnits.FirstOrDefault(u => u.Id == unitId);
        var visited = new HashSet<Guid>();
        while (current is not null)
        {
            if (!visited.Add(current.Id)) break;
            depth++;
            current = current.ParentId.HasValue
                ? _store.OrganizationUnits.FirstOrDefault(u => u.Id == current.ParentId.Value)
                : null;
        }

        return depth;
    }

    public IReadOnlyList<OrganizationUnit> GetAncestryPath(Guid unitId)
    {
        var path = new List<OrganizationUnit>();
        var current = _store.OrganizationUnits.FirstOrDefault(u => u.Id == unitId);
        var visited = new HashSet<Guid>();
        while (current is not null && visited.Add(current.Id))
        {
            path.Add(current);
            current = current.ParentId.HasValue
                ? _store.OrganizationUnits.FirstOrDefault(u => u.Id == current.ParentId.Value)
                : null;
        }

        path.Reverse();
        return path;
    }

    /// <summary>AT-04: Transfer staff out of a position; workflow queue remains bound to the Position.</summary>
    public PositionAssignment TransferStaffPosition(
        Guid staffId,
        Guid fromPositionId,
        Guid toPositionId,
        Guid actorStaffId,
        string reason)
    {
        var existing = _store.PositionAssignments.FirstOrDefault(a =>
            a.StaffId == staffId && a.PositionId == fromPositionId && a.IsActive);

        if (existing is not null)
        {
            existing.IsActive = false;
            existing.EffectiveTo = DateTimeOffset.UtcNow;
        }

        var targetPosition = _store.Positions.FirstOrDefault(p => p.Id == toPositionId)
            ?? throw new InvalidOperationException("Target position not found.");

        var newAssignment = new PositionAssignment
        {
            StaffId = staffId,
            PositionId = toPositionId,
            OrganizationUnitId = targetPosition.OrganizationUnitId,
            AssignmentType = "SUBSTANTIVE",
            EffectiveFrom = DateTimeOffset.UtcNow,
            IsActive = true
        };

        _store.PositionAssignments.Add(newAssignment);
        _audit.Record(actorStaffId, null, "STAFF_TRANSFER", "PositionAssignment", newAssignment.Id.ToString(),
            AuditResult.Success, $"Transferred staff {staffId} from {fromPositionId} to {toPositionId}: {reason}");
        return newAssignment;
    }

    /// <summary>Section 4 & 8.2: Time-bound acting delegation (never grants use of delegator's signing key).</summary>
    public Delegation CreateDelegation(
        Guid delegatorStaffId,
        Guid delegateStaffId,
        Guid positionId,
        string reason,
        DateTimeOffset startsAt,
        DateTimeOffset expiresAt,
        Guid approvedByStaffId)
    {
        if (expiresAt <= startsAt)
        {
            throw new InvalidOperationException("Delegation expiry must be after start time.");
        }

        var delegation = new Delegation
        {
            DelegatorStaffId = delegatorStaffId,
            DelegateStaffId = delegateStaffId,
            PositionId = positionId,
            Reason = reason,
            ApprovedByStaffId = approvedByStaffId,
            StartsAt = startsAt,
            ExpiresAt = expiresAt
        };

        _store.Delegations.Add(delegation);
        _audit.Record(approvedByStaffId, positionId, "DELEGATION_GRANTED", "Delegation", delegation.Id.ToString(),
            AuditResult.Success, $"Delegated position {positionId} from {delegatorStaffId} to {delegateStaffId} until {expiresAt:O}");
        return delegation;
    }

    public void RevokeDelegation(Guid delegationId, Guid actorStaffId, string reason)
    {
        var delegation = _store.Delegations.FirstOrDefault(d => d.Id == delegationId)
            ?? throw new InvalidOperationException("Delegation not found.");

        delegation.RevokedAt = DateTimeOffset.UtcNow;
        delegation.RevocationReason = reason;
        _audit.Record(actorStaffId, delegation.PositionId, "DELEGATION_REVOKED", "Delegation", delegation.Id.ToString(),
            AuditResult.Success, reason);
    }

    private bool IsDescendant(Guid candidateId, Guid ancestorId)
    {
        var current = _store.OrganizationUnits.FirstOrDefault(u => u.Id == candidateId);
        var visited = new HashSet<Guid>();
        while (current is not null && visited.Add(current.Id))
        {
            if (current.ParentId == ancestorId) return true;
            current = current.ParentId.HasValue
                ? _store.OrganizationUnits.FirstOrDefault(u => u.Id == current.ParentId.Value)
                : null;
        }

        return false;
    }
}

