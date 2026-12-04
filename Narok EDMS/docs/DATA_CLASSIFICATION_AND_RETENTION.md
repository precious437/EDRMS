# Data Classification, Retention & Legal Reference Baseline

Reference: **TOR Sections 6.3, 6.5, 6.11, 14 & Appendix C**

## 1. Security Classification Tiers

| Code | Level | Description | MFA Required | Mobile View | Sealed Compartment |
| :--- | :---: | :--- | :---: | :---: | :---: |
| `PUBLIC` | 0 | Published notices, approved gazetted documents, public-safe verification metadata | No | Yes | No |
| `INTERNAL` | 1 | Routine county administrative memos, schedules, general circulars | No | Yes (low-risk) | No |
| `CONFIDENTIAL` | 2 | Departmental correspondence, procurement evaluations, contracts, internal finance | Yes | No | Optional |
| `RESTRICTED` | 3 | Executive/CS sensitive minutes, legal advice, audit investigations, land adjudications | Yes | No | Yes |
| `SEALED_HR` | 4 | HR/Pensions disciplinary, medical, payroll, and sensitive staff dossier compartments | Yes | No | Mandatory |

## 2. Baseline Retention Schedules (Subject to KNADS Cap 19 Concurrence)

| Rule Code | Record Series | Trigger Event | Active | Semi-Active | Final Disposition |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `RET-GEN-01` | General County Correspondence | Case Closure | 2 yrs | 5 yrs | Review / Authorized Destruction |
| `RET-FIN-01` | Finance, Payments & Procurement | Financial Year End | 3 yrs | 7 yrs | Review / Authorized Destruction |
| `RET-HR-01` | Staff Service & Pensions Dossiers | Separation / Retirement | 5 yrs | 50 yrs | Permanent Archive (KNADS) |
| `RET-LEG-01` | Legal Contracts, Deeds & Litigation | Contract/Case End | 5 yrs | 15 yrs | Permanent Archive / Review |
| `RET-EXEC-01` | County Executive & CS Minutes | Declaration | 5 yrs | 20 yrs | Permanent Archive (KNADS) |

> **Mandatory Legal Safeguards:**
> - Digitization alone is **not** authority to destroy paper originals (Section 14.8).
> - Active **Legal Holds** (`LITIGATION`, `INVESTIGATION`, `AUDIT`, `PRESERVATION_NOTICE`) strictly block all deletion or disposal (GOV-02).
> - Authorized destruction requires **dual control** (proposer + separate approver) and generates a permanent Destruction Certificate (`DisposalAuthority`).

## 3. Statutory & Technical Reference Base (Appendix C)
- ICT Authority ERMS Standard (`ICTA.4.2.003:2023`)
- ICT Authority Digitization of Public Records Standard (`ICTA-4.3.003:2023`, >= 300 PPI ordinary documents)
- Data Protection Act 2019 & General Regulations 2021 (ODPC)
- Public Archives and Documentation Service Act (Cap 19) / KNADS
- Access to Information Act 2016
- Communications Authority NPKI & Government Certification Authority (GovCA)

