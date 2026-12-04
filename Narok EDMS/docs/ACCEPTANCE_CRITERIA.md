# Narok EDMS — Acceptance Tests (AT-01 to AT-15) & Proposed NFR Targets

Reference: **TOR Sections 13, 17 & 20**

## 1. Non-Negotiable Acceptance Tests (Automated in `tests/acceptance.test.js`)

| Test ID | Test Name | Mandatory Evidence |
| :--- | :--- | :--- |
| **AT-01** | Unlimited-depth hierarchy | Create 6+ nested units, move/rename one unit, and verify authority and change history are retained. |
| **AT-02** | Sensitive staff file | Ordinary user (and ICT admin) cannot search, preview, infer title, download, or export a sealed HR component. |
| **AT-03** | Registry–CS–Department routing | Track every send, acknowledgment, minute, return, approval, signing, and dispatch with actor and timestamp. |
| **AT-04** | Staff transfer / acting | Workflow remains bound to the office/position queue; expired delegate loses access immediately. |
| **AT-05** | Approval versus sign | Demonstrate distinct internal workflow approval vs. certificate-based digital signature with independent verification. |
| **AT-06** | Tamper attempt | Modifying a signed file invalidates its signature verification; declared master record remains unchanged. |
| **AT-07** | Physical file control | Issue barcode, checkout/handover, flag overdue loan, return, and trace custody end-to-end. |
| **AT-08** | Record lifecycle | Declare record, apply retention rule, apply legal hold, block unauthorized deletion, release hold, and execute dual-control disposition with certificate. |
| **AT-09** | Malicious upload | Quarantine infected/executable upload and log security event without exposing preview workers. |
| **AT-10** | Bulk migration | Reconcile sample legacy batch import with file count, SHA-256 checksums, metadata, scan QA (>= 98%), and exceptions. |
| **AT-11** | Security-negative tests | Confirm zero leakage via direct API URL, thumbnails/previews, search snippets, analytics reports, or expired delegated links. |
| **AT-12** | Backup and DR | Execute timed backup and restore to alternate store with verified record & hash consistency. |
| **AT-13** | External release | Generate permanently redacted derivative copy and ATI release log while keeping original master intact. |
| **AT-14** | Audit chain | Prove audit entries survive administrative changes and detect attempted tampering of the log chain. |
| **AT-15** | Department workflow edit | Configure a new department-specific approval workflow via API/config without source-code changes. |

## 2. Proposed Non-Functional Service Level Targets (Section 13)
- **Availability:** 99.9% monthly for staffed production access (excluding approved maintenance)
- **Response Time:** Metadata search <= 3 s (P95); routine PDF preview <= 5 s (P95)
- **Capacity:** Scalable to 1,000 concurrent sessions and 10 million records
- **Recovery:** RPO <= 4 hours; RTO <= 8 hours (validated via timed restoration)
- **Security & Audit:** Zero unresolved critical/high vulnerabilities at go-live; 100% capture of mandatory events; 100% authorization trimming under negative tests
- **Scanning QA:** >= 98% correctly indexed records at pilot QA (300 PPI standard baseline)

