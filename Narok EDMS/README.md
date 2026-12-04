# Narok County Government — Countywide Electronic Document & Records Management System (Narok EDMS)

**Stack:** C# / .NET 8 (ASP.NET Core Clean Architecture) + PostgreSQL Schema (`db/schema.sql`) + Responsive County Portal  
**Owner:** Narok County Government — Department of ICT & e-Government (Digital Systems Unit)  
**Basis:** Functional and Technical Terms of Reference (TOR) v1.0 (5 November 2026)  
**Compliance Baseline:** ICTA.4.2.003:2023 (ERMS), ICTA-4.3.003:2023 (Digitization), Data Protection Act 2019, Public Archives & Documentation Service Act (Cap 19), Access to Information Act 2016, Communications Authority NPKI / GovCA.

## Solution Architecture

```text
Narok EDMS/
├── NarokEdms.sln
├── Dockerfile & docker-compose.yml
├── db/
│   └── schema.sql                                  # PostgreSQL DDL for all 33+ TOR entities
├── docs/
│   ├── ARCHITECTURE.md                             # Clean Architecture & ABAC security model
│   ├── DATA_CLASSIFICATION_AND_RETENTION.md        # Security tiers, KNADS schedules & statutory base
│   ├── ACCEPTANCE_CRITERIA.md                      # AT-01 to AT-15 matrix & Section 13 NFR targets
│   └── INCEPTION_CHECKLIST.md                      # Rollout Phases 0-4 & Appendix D checklist
├── src/
│   ├── NarokEdms.Domain/                           # Pure C# domain model (33 TOR entities & enums)
│   │   ├── Enums/EdmsEnums.cs
│   │   └── Entities/
│   │       ├── OrganizationEntities.cs             # Arbitrary-depth OrgUnit, Office, Position, Staff, Delegation, Registry
│   │       ├── RecordsEntities.cs                  # FilePlan, CaseFile, Sealed HR Subfolders, Document, RecordDeclaration, PhysicalAsset
│   │       ├── WorkflowEntities.cs                 # Versioned WorkflowDefinition, Instance, Task, TaskDecision, CommentMinute
│   │       └── GovernanceEntities.cs               # AccessGrant, Approval, Signature, Stamp, Dispatch, LegalHold, Disposal, AuditEvent
│   ├── NarokEdms.Application/                      # Business rules, policy engine & domain services
│   │   ├── Interfaces/IEdmsContracts.cs
│   │   ├── Policy/AccessControlEngine.cs           # Section 8.1 RBAC + ABAC default-deny evaluator
│   │   └── Services/
│   │       ├── AuditService.cs                     # Append-only SHA-256 hash-chained audit trail (AT-14)
│   │       ├── OrganizationService.cs              # Unlimited-depth org tree & time-bound delegation (AT-01, AT-04)
│   │       ├── RegistryService.cs                  # Incoming correspondence, receipts & sealed intake (REG-01..07)
│   │       ├── RecordsService.cs                   # HR dossiers, declaration, retention, legal hold, redaction, migration (AT-02, AT-08..10, AT-13)
│   │       ├── WorkflowService.cs                  # Configurable workflows, CS routing, secretariat triage (AT-03, AT-04, AT-15)
│   │       ├── SigningService.cs                   # Approval vs Stamp vs GovCA PKI signing & tamper checks (AT-05, AT-06)
│   │       ├── PhysicalFileService.cs              # Barcode custody, loans & overdue tracking (AT-07)
│   │       └── SearchAndAnalyticsService.cs        # 100% security-trimmed search & non-leaking KPIs (AT-02, AT-11)
│   ├── NarokEdms.Infrastructure/                   # Persistence, object store, quarantine, DR & integrations
│   │   ├── Persistence/InMemoryEdmsStore.cs        # Thread-safe store + timed DR backup/restore (AT-12)
│   │   ├── Persistence/NarokCountySeedData.cs      # County Executive, HR/Pensions, CS Office & Finance pilot data
│   │   ├── Storage/LocalObjectStore.cs             # Binary object store + SHA-256 + malware quarantine (AT-09)
│   │   └── Integrations/CountyIntegrations.cs      # GovCA/NPKI, Email, HRIS, IFMIS, IRMS/eCitizen, e-DAMS/GIS, SMS, SIEM
│   └── NarokEdms.Api/                              # ASP.NET Core 8 REST API (/api/v1/*) & County Web Portal
│       ├── Program.cs
│       ├── appsettings.json
│       ├── Controllers/                            # Modular REST API controllers
│       └── wwwroot/                                # Clickable EDRMS Portal (Deliverable 16)
└── tests/
    └── NarokEdms.Tests/
        └── AcceptanceTests.cs                      # Automated xUnit suite covering AT-01 through AT-15
```

## Quick Start (Requires .NET 8 SDK)

```powershell
# 1. Install .NET 8 SDK if not installed:
winget install Microsoft.DotNet.SDK.8

# 2. Build the entire solution
dotnet build NarokEdms.sln

# 3. Run all 15 TOR Acceptance Tests (AT-01 through AT-15)
dotnet test NarokEdms.sln

# 4. Run the Narok EDMS API & Interactive County Web Portal
dotnet run --project src\NarokEdms.Api\NarokEdms.Api.csproj
```

Then browse to `http://localhost:5050` to access the **Narok County Government EDRMS Portal**.
