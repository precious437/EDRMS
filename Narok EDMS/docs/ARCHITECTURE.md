# Narok EDMS — Technical Architecture Specification (C# / .NET 8)

Reference: **Narok County Government EDRMS Functional & Technical TOR (Sections 10, 11, 12 & 13)**

## 1. Clean Architecture Layer Mapping

| TOR Layer (Section 11) | C# Project / Namespace | Key Responsibilities |
| :--- | :--- | :--- |
| **Web / Mobile Client** | `NarokEdms.Api/wwwroot/` | Responsive County Portal covering Registry Workbench, Workflow Inbox, CS Office, HR/Pensions Dossiers, Signing & Verification, Physical File Custody, Search, Org Tree & Audit Chain. |
| **Identity & Policy** | `NarokEdms.Application.Policy.AccessControlEngine` | Default-deny RBAC + ABAC evaluator combining identity, active position, role, department ownership, sensitivity, workflow assignment, purposeful grants, non-expired delegation, MFA, and break-glass rules. |
| **Workflow & Business Rules** | `NarokEdms.Application.Services.WorkflowService` | Versioned department-configurable workflow definitions (AT-15), Appendix B state machine, secretariat triage without impersonation (WF-07), handoff audit chain (WF-08), SLA & escalations. |
| **Records Services** | `NarokEdms.Application.Services.RecordsService`, `PhysicalFileService` | File plan, document-vs-record declaration, SHA-256 integrity, sealed HR subfolders, retention schedules, legal holds, dual-control disposition, permanent redaction derivatives, barcode physical custody. |
| **Content Services** | `NarokEdms.Infrastructure.Storage.LocalObjectStore`, `SearchAndAnalyticsService` | External binary object storage separated from transactional DB, upload malware/executable quarantine (AT-09), English/Kiswahili synonym indexing, and 100% security-trimmed search. |
| **Signing & Trust** | `NarokEdms.Application.Services.SigningService`, `GovCaPkiAdapter` | Separates internal approval, verifiable visual stamps, and GovCA/NPKI PKI certificate-based digital signatures; public-safe QR/hash verification without revealing confidential content. |
| **Integration Services** | `NarokEdms.Api.Controllers`, `NarokEdms.Infrastructure.Integrations` | Versioned REST `/api/v1/*`, idempotent event outbox, retry/dead-letter queue, and authorized adapters for County Email, HRIS/Pensions, IFMIS, IRMS/eCitizen, e-DAMS/GIS, GovCA, SMS, and SIEM. |
| **Data & Audit Layer** | `db/schema.sql`, `InMemoryEdmsStore`, `AuditService` | Complete 33-entity relational schema, backup/DR timed snapshots (AT-12), and append-only SHA-256 hash-chained tamper-evident audit logs (AT-14). |

## 2. Mandatory Permission Evaluation Formula (Section 8.1)

```text
Access Decision =
  Authenticated Identity
  + Active Office / Position
  + Role
  + Department / Records Ownership
  + Record Sensitivity & Sealed Compartment Status
  + Active Workflow Assignment or Purposeful Access Grant
  + Valid Non-Expired Delegation (Never Impersonated Signing)
  + MFA / Device / Time Conditions
  + Legal Hold / Break-Glass Exception
=> DEFAULT IS DENY
```

Seniority, organization hierarchy, and ICT System Platform Administrator status **never** automatically expose sealed record content (Section 4 & Section 8).
