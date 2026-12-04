using NarokEdms.Domain.Enums;

namespace NarokEdms.Domain.Entities;

public sealed record OrgUnitChangeEntry(
    DateTimeOffset ChangedAt,
    string Action,
    string PreviousValue,
    string NewValue,
    Guid ChangedByStaffId,
    string Reason);

/// <summary>
/// Entity 1: Arbitrary-depth versioned organization unit tree (TOR Section 4 & ORG-01).
/// </summary>
public sealed class OrganizationUnit
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public OrgUnitType UnitType { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string OfficeLocation { get; set; } = string.Empty;
    public OrgUnitStatus Status { get; set; } = OrgUnitStatus.Active;
    public DateTimeOffset EffectiveFrom { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveTo { get; set; }
    public List<OrgUnitChangeEntry> ChangeHistory { get; init; } = new();
}

/// <summary>Entity 2: Office within an organization unit.</summary>
public sealed class Office
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrganizationUnitId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PhysicalLocation { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// Entity 3: Office/Position defined independently of named individuals (TOR Section 4 & ORG-02).
/// Workflow ownership stays with the position/queue on transfer, leave or restructuring.
/// </summary>
public sealed class Position
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OfficeId { get; set; }
    public Guid OrganizationUnitId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? ReportingToPositionId { get; set; }
    public decimal? FinancialApprovalLimitKes { get; set; }
    public List<string> SigningMandates { get; init; } = new();
    public bool CanSignAdvancedPki { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset EffectiveFrom { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveTo { get; set; }
}

/// <summary>Entity 4: StaffIdentity with multi-role and multi-identifier support (ORG-04, HR-05).</summary>
public sealed class StaffIdentity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string PayrollNumber { get; set; } = string.Empty;
    public List<string> AlternateIdentifiers { get; init; } = new();
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public List<SystemRole> Roles { get; init; } = new();
    public bool MfaEnabled { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string EmploymentStatus { get; set; } = "ACTIVE"; // ACTIVE, TRANSFERRED, RETIRED, TERMINATED
    /// <summary>Public certificate subject DN only; private keys NEVER stored in DB (SIG-07).</summary>
    public string? PkiCertificateSubjectDn { get; set; }
}

/// <summary>Entity 5: PositionAssignment supporting multiple active positions & committees (ORG-05).</summary>
public sealed class PositionAssignment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StaffId { get; set; }
    public Guid PositionId { get; set; }
    public Guid OrganizationUnitId { get; set; }
    public string AssignmentType { get; set; } = "SUBSTANTIVE"; // SUBSTANTIVE, ACTING, COMMITTEE, EXTERNAL_REVIEWER
    public List<string> ExplicitPermissions { get; init; } = new();
    public DateTimeOffset EffectiveFrom { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;

    public bool IsEffectiveAt(DateTimeOffset timestamp) =>
        IsActive && timestamp >= EffectiveFrom && (!EffectiveTo.HasValue || timestamp <= EffectiveTo.Value);
}

/// <summary>
/// Entity 6: Time-bound Delegation/Acting authority (TOR Section 4 & 8.2).
/// Enforces invariant that delegation NEVER permits use of another person's cryptographic signing key.
/// </summary>
public sealed class Delegation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid DelegatorStaffId { get; set; }
    public Guid DelegateStaffId { get; set; }
    public Guid PositionId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid? ApprovedByStaffId { get; set; }
    public bool CanUseDelegatorSigningKey => false; // Non-negotiable TOR Section 4 & 8.2 invariant
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? RevocationReason { get; set; }

    public bool IsValidAt(DateTimeOffset timestamp) =>
        RevokedAt is null && timestamp >= StartsAt && timestamp <= ExpiresAt;
}

/// <summary>Entity 7: Registry (Central, Departmental, Section, SubCounty, Confidential - ORG-03).</summary>
public sealed class Registry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OrganizationUnitId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public RegistryType RegistryType { get; set; }
    public string Location { get; set; } = string.Empty;
    public List<Guid> DutyPositionIds { get; init; } = new();
    public bool IsActive { get; set; } = true;
}

