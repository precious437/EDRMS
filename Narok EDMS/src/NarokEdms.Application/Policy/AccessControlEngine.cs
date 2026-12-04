using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Policy;

public sealed record AccessContext(
    Guid StaffId,
    string RequestedAction, // VIEW_METADATA, VIEW_CONTENT, DOWNLOAD, PRINT, EDIT, SIGN, APPROVE, EXPORT
    bool MfaVerified = false,
    bool IsMobileDevice = false,
    DateTimeOffset? EvaluatedAt = null);

public sealed record AccessDecision(
    bool Allowed,
    string Reason,
    bool ContentVisible,
    bool MetadataStubOnly);

/// <summary>
/// TOR Section 8.1 Mandatory Permission Evaluation Engine (RBAC + ABAC, Default Deny):
/// Access decision = authenticated identity + active office/position + role + department/records ownership
/// + record sensitivity + workflow assignment + purpose + delegation + time/location/device conditions
/// + legal hold/exception. Default is deny.
/// </summary>
public sealed class AccessControlEngine
{
    private readonly IEdmsStore _store;

    public AccessControlEngine(IEdmsStore store)
    {
        _store = store;
    }

    public AccessDecision EvaluateDocumentAccess(AccessContext ctx, Document document, CaseFile? caseFile = null)
    {
        var now = ctx.EvaluatedAt ?? DateTimeOffset.UtcNow;
        var staff = _store.StaffIdentities.FirstOrDefault(s => s.Id == ctx.StaffId);
        if (staff is null || !staff.IsActive)
        {
            return new AccessDecision(false, "DENY: Identity inactive or not found.", false, false);
        }

        caseFile ??= _store.CaseFiles.FirstOrDefault(c => c.Id == document.CaseFileId);
        var isSealed = document.IsSealed || (caseFile?.IsSealedCompartment ?? false) ||
                       document.SensitivityLevel == SensitivityLevel.SealedHr;

        // Device restriction (UX-02): mobile access prohibited for Confidential/Restricted/Sealed records
        if (ctx.IsMobileDevice && document.SensitivityLevel >= SensitivityLevel.Confidential)
        {
            return new AccessDecision(false, "DENY: Mobile access prohibited for high-sensitivity records (UX-02).", false, false);
        }

        // MFA enforcement (Section 10): privileged, sensitive, and signing operations require MFA
        if ((document.SensitivityLevel >= SensitivityLevel.Confidential || ctx.RequestedAction == "SIGN") && !ctx.MfaVerified)
        {
            return new AccessDecision(false, "DENY: MFA verification required for sensitive or signing operations (Section 10).", false, false);
        }

        // Segregation of duties (Section 4 & 8): SystemPlatformAdmin & IdentitySecurityAdmin NEVER automatically see sealed content
        var isAdminOnly = staff.Roles.All(r =>
            r is SystemRole.SystemPlatformAdmin or SystemRole.IdentitySecurityAdmin);
        if (isAdminOnly && isSealed)
        {
            return new AccessDecision(false, "DENY: ICT/Identity administrators lack automatic entitlement to sealed records (Section 4 & 8).", false, false);
        }

        // Active substantive positions & valid non-expired delegations (AT-04)
        var activePositionIds = GetEffectivePositionIds(staff.Id, now);
        var activeUnitIds = GetEffectiveUnitIds(staff.Id, activePositionIds, now);

        // 1. Purposeful time-bounded AccessGrant (HR-03, CS action window, Break-glass)
        var validGrant = _store.AccessGrants.FirstOrDefault(g =>
            g.GranteeStaffId == staff.Id &&
            g.IsActiveAt(now) &&
            ((g.ResourceType == "DOCUMENT" && g.ResourceId == document.Id) ||
             (g.ResourceType == "CASE_FILE" && g.ResourceId == document.CaseFileId)) &&
            g.Permissions.Contains(ctx.RequestedAction));

        if (validGrant is not null)
        {
            return new AccessDecision(true, $"ALLOW: Purposeful access grant ({validGrant.Purpose}).", true, false);
        }

        // 2. Active Workflow Task assignment (either substantive position or active non-expired delegation)
        var activeTask = _store.Tasks.FirstOrDefault(t =>
            (t.DocumentId == document.Id || t.CaseFileId == document.CaseFileId) &&
            t.Status is not (Domain.Enums.TaskStatus.Completed or Domain.Enums.TaskStatus.Recalled) &&
            activePositionIds.Contains(t.IntendedPositionId));

        if (activeTask is not null)
        {
            if (activeTask.RestrictedCoverOnly && ctx.RequestedAction != "VIEW_METADATA")
            {
                return new AccessDecision(false, "DENY: Task permits safe cover sheet metadata only; sealed content restricted (WF-06).", false, true);
            }

            return new AccessDecision(true, "ALLOW: Active workflow task assignment on authorized position queue.", true, false);
        }

        // 3. Sealed HR / Pensions strict compartmentalization (HR-01..06, AT-02)
        if (isSealed)
        {
            var isAuthorizedHrPensions = staff.Roles.Contains(SystemRole.HrPensionsOfficer) &&
                                         activeUnitIds.Contains(document.OwningUnitId);
            if (isAuthorizedHrPensions)
            {
                return new AccessDecision(true, "ALLOW: Authorized HR/Pensions custodian for owning compartment.", true, false);
            }

            // Registry officer may register/route sealed intake using safe metadata stub only (REG-06, HR-03)
            if (staff.Roles.Contains(SystemRole.RegistryOfficer) && ctx.RequestedAction == "VIEW_METADATA")
            {
                return new AccessDecision(true, "ALLOW_STUB: Registry officer limited to safe tracking stub (REG-06/HR-03).", false, true);
            }

            return new AccessDecision(false, "DENY: Sealed compartment requires explicit HR/Pensions custody or time-bound access grant (AT-02).", false, false);
        }

        // 4. Public records
        if (document.SensitivityLevel == SensitivityLevel.Public && ctx.RequestedAction is "VIEW_METADATA" or "VIEW_CONTENT")
        {
            return new AccessDecision(true, "ALLOW: Public classification.", true, false);
        }

        // 5. Departmental / Owning Unit Records Access (Departmental partitioning - Section 4)
        var inOwningUnit = activeUnitIds.Contains(document.OwningUnitId);
        if (inOwningUnit && document.SensitivityLevel <= SensitivityLevel.Confidential)
        {
            return new AccessDecision(true, "ALLOW: Owning department authorized officer.", true, false);
        }

        // 6. Records Administrator / Registry Officer for non-sealed departmental/central records
        if (staff.Roles.Contains(SystemRole.RecordsAdmin) && !isSealed)
        {
            return new AccessDecision(true, "ALLOW: Records Administrator governance scope.", true, false);
        }

        if (staff.Roles.Contains(SystemRole.RegistryOfficer) &&
            document.SensitivityLevel <= SensitivityLevel.Confidential &&
            !isSealed)
        {
            return new AccessDecision(true, "ALLOW: Registry intake and routing scope.", true, false);
        }

        // 7. Creator access for own unsealed drafts
        if (document.CreatedByStaffId == staff.Id && !isSealed)
        {
            return new AccessDecision(true, "ALLOW: Document author.", true, false);
        }

        // Default Deny (Section 8.1)
        return new AccessDecision(false, "DENY: Default deny — no matching authorization rule (Section 8.1).", false, false);
    }

    public HashSet<Guid> GetEffectivePositionIds(Guid staffId, DateTimeOffset atTime)
    {
        var result = new HashSet<Guid>();

        foreach (var assign in _store.PositionAssignments.Where(a => a.StaffId == staffId && a.IsEffectiveAt(atTime)))
        {
            result.Add(assign.PositionId);
        }

        foreach (var del in _store.Delegations.Where(d => d.DelegateStaffId == staffId && d.IsValidAt(atTime)))
        {
            result.Add(del.PositionId);
        }

        return result;
    }

    public HashSet<Guid> GetEffectiveUnitIds(Guid staffId, HashSet<Guid> positionIds, DateTimeOffset atTime)
    {
        var units = new HashSet<Guid>();
        foreach (var assign in _store.PositionAssignments.Where(a => a.StaffId == staffId && a.IsEffectiveAt(atTime)))
        {
            units.Add(assign.OrganizationUnitId);
        }

        foreach (var pos in _store.Positions.Where(p => positionIds.Contains(p.Id)))
        {
            units.Add(pos.OrganizationUnitId);
        }

        return units;
    }
}

