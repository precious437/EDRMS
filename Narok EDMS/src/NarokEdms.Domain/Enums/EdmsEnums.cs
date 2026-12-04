namespace NarokEdms.Domain.Enums;

/// <summary>
/// Arbitrary-depth organization unit types (TOR Section 4 & ORG-01).
/// Not restricted to any fixed depth.
/// </summary>
public enum OrgUnitType
{
    County,
    ExecutiveOffice,
    Department,
    Directorate,
    Division,
    Section,
    Unit,
    Desk,
    SubCounty,
    RegistryUnit,
    Custom
}

public enum OrgUnitStatus
{
    Active,
    Merged,
    Renamed,
    Closed
}

/// <summary>TOR ORG-03 supported registry types.</summary>
public enum RegistryType
{
    CountyCentral,
    Departmental,
    Section,
    SubCounty,
    Offsite,
    SpecialConfidential
}

/// <summary>TOR Section 8 roles with segregation of duties.</summary>
public enum SystemRole
{
    SystemPlatformAdmin,
    IdentitySecurityAdmin,
    RecordsAdmin,
    RegistryOfficer,
    DepartmentalRecordsOwner,
    OfficerReviewer,
    ChiefOfficer,
    Cecm,
    CountySecretary,
    SecretariatOfficer,
    HrPensionsOfficer,
    DataProtectionOfficer,
    InternalAuditor,
    ExternalUser
}

/// <summary>TOR Data Classification & Sensitivity Tiers.</summary>
public enum SensitivityLevel
{
    Public = 0,
    Internal = 1,
    Confidential = 2,
    Restricted = 3,
    SealedHr = 4
}

public enum DossierType
{
    Correspondence,
    StaffPension,
    Legal,
    Finance,
    Procurement,
    Lands,
    Project,
    PublicComplaint,
    AccessToInformation
}

/// <summary>TOR Section 9 document signing & lifecycle states.</summary>
public enum DocumentLifecycleState
{
    Draft,
    UnderReview,
    ApprovedForSignature,
    PartiallySigned,
    FullySigned,
    DispatchedRecorded,
    DeclaredRecord,
    Superseded,
    Revoked,
    Archived,
    Disposed
}

/// <summary>TOR WF-02 workflow execution patterns.</summary>
public enum WorkflowMode
{
    Serial,
    Parallel,
    Conditional,
    Consensus,
    Quorum,
    Delegated,
    AdHocReferral
}

/// <summary>TOR Appendix B recommended business workflow states.</summary>
public enum WorkflowState
{
    Registered,
    Classified,
    Routed,
    ReceivedAcknowledged,
    UnderReview,
    ReturnedForInformation,
    Recommended,
    Approved,
    Rejected,
    AwaitingSignature,
    Signed,
    Dispatched,
    Closed,
    Archived,
    Disposed
}

/// <summary>TOR Appendix B parallel workflow states.</summary>
public enum WorkflowParallelState
{
    OnHold,
    LegalHold,
    Escalated,
    RecalledBeforeReceipt,
    Reassigned,
    CancelledWithReason
}

/// <summary>TOR WF-03 required task actions.</summary>
public enum WorkflowAction
{
    Receive,
    View,
    Acknowledge,
    Minute,
    Assign,
    Review,
    Recommend,
    Endorse,
    Approve,
    Reject,
    RequestInformation,
    Sign,
    Dispatch,
    Close,
    Archive,
    ReturnForCorrection,
    Recall,
    Reassign
}

public enum TaskStatus
{
    Pending,
    Acknowledged,
    InProgress,
    Completed,
    Recalled,
    Escalated
}

public enum ApprovalDecision
{
    Recommended,
    Endorsed,
    Approved,
    Rejected
}

/// <summary>TOR SIG-01 & Section 9 distinct evidence levels.</summary>
public enum SignatureLevel
{
    WorkflowApprovalOnly,
    VisualESignature,
    AdvancedCertificatePki
}

/// <summary>TOR SIG-05 county/departmental stamps.</summary>
public enum StampType
{
    Received,
    Approved,
    Paid,
    Certified,
    CountySeal,
    DepartmentalSeal
}

public enum IntakeChannel
{
    WalkInMail,
    Courier,
    InterOfficeMail,
    Email,
    CitizenPortal,
    DigitizedLegacy
}

public enum DispatchChannel
{
    Courier,
    Email,
    ExternalPortal,
    HandDelivery,
    InterOffice
}

public enum PhysicalAssetStatus
{
    InRegistry,
    OnLoan,
    InTransit,
    Overdue,
    Missing,
    Archived
}

public enum PhysicalMovementType
{
    Checkout,
    Handover,
    Receipt,
    Transfer,
    Return,
    InventoryAudit,
    ExceptionReported
}

public enum LegalHoldAuthority
{
    Litigation,
    Investigation,
    ActiveAudit,
    PreservationNotice
}

public enum DisposalAction
{
    ArchivalTransfer,
    AuthorizedDestruction
}

public enum AuditResult
{
    Allow,
    Deny,
    Success,
    Failure,
    Quarantined
}

public enum IntegrationSystem
{
    CountyEmailWorkspace,
    HrisPayrollPensions,
    IfmisEProcurement,
    CountyRevenueIrmsECitizen,
    EdamsGisLands,
    ProjectsJobsComplaints,
    NationalPkiGovCa,
    SmsSecurePortal,
    AuditSiemDirectory
}

