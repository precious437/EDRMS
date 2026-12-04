-- =============================================================================
-- NAROK COUNTY GOVERNMENT — COUNTYWIDE EDRMS (NAROK EDMS)
-- Relational Transactional Database Schema (PostgreSQL 16+ Reference DDL)
-- Derived from TOR Section 4, 5, 8, 9, 10, 11.1, Appendix A & Appendix B
-- Covers all 33 Core Conceptual Data Entities
-- =============================================================================

CREATE EXTENSION IF NOT EXISTS "pgcrypto";

-- -----------------------------------------------------------------------------
-- 1. ORGANISATIONAL HIERARCHY, IDENTITY & AUTHORITY (Section 4 & 6.1)
-- -----------------------------------------------------------------------------

-- 1. OrganizationUnit (arbitrary-depth versioned tree; NO fixed depth limit)
CREATE TABLE organization_units (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    parent_id         UUID REFERENCES organization_units(id),
    unit_type         VARCHAR(64) NOT NULL, -- County, ExecutiveOffice, Department, Directorate, Division, Section, Unit, Desk, Registry, SubCounty
    code              VARCHAR(64) NOT NULL UNIQUE,
    name              VARCHAR(255) NOT NULL,
    office_location   VARCHAR(255),
    status            VARCHAR(32) NOT NULL DEFAULT 'ACTIVE', -- ACTIVE, MERGED, RENAMED, CLOSED
    effective_from    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    effective_to      TIMESTAMPTZ,
    change_history    JSONB NOT NULL DEFAULT '[]'::jsonb,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX idx_org_units_parent ON organization_units(parent_id);

-- 2. Office
CREATE TABLE offices (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    org_unit_id       UUID NOT NULL REFERENCES organization_units(id),
    code              VARCHAR(64) NOT NULL UNIQUE,
    name              VARCHAR(255) NOT NULL,
    physical_location VARCHAR(255),
    status            VARCHAR(32) NOT NULL DEFAULT 'ACTIVE',
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 3. Position (independent of named individuals - ORG-02)
CREATE TABLE positions (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    office_id           UUID NOT NULL REFERENCES offices(id),
    org_unit_id         UUID NOT NULL REFERENCES organization_units(id),
    code                VARCHAR(64) NOT NULL UNIQUE,
    title               VARCHAR(255) NOT NULL, -- County Secretary, CECM, Chief Officer, Director, Section Head, Registry Clerk
    reporting_to_id     UUID REFERENCES positions(id),
    approval_mandate    JSONB NOT NULL DEFAULT '{}'::jsonb,
    signing_matrix      JSONB NOT NULL DEFAULT '{}'::jsonb,
    status              VARCHAR(32) NOT NULL DEFAULT 'ACTIVE',
    effective_from      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    effective_to        TIMESTAMPTZ
);

-- 4. StaffIdentity
CREATE TABLE staff_identities (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    payroll_number       VARCHAR(64) UNIQUE,
    alternate_identifiers JSONB NOT NULL DEFAULT '[]'::jsonb, -- HR-05 multiple employee identifiers
    username             VARCHAR(128) NOT NULL UNIQUE,
    full_name            VARCHAR(255) NOT NULL,
    email                VARCHAR(255) NOT NULL UNIQUE,
    phone                VARCHAR(64),
    roles                TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    mfa_enabled          BOOLEAN NOT NULL DEFAULT TRUE,
    status               VARCHAR(32) NOT NULL DEFAULT 'ACTIVE', -- ACTIVE, INACTIVE, TRANSFERRED, RETIRED, TERMINATED
    pki_certificate_dn   VARCHAR(512), -- Public cert DN only; NEVER store private keys (SIG-07)
    created_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 5. PositionAssignment (multi-position & committee membership - ORG-05)
CREATE TABLE position_assignments (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    staff_id          UUID NOT NULL REFERENCES staff_identities(id),
    position_id       UUID NOT NULL REFERENCES positions(id),
    org_unit_id       UUID NOT NULL REFERENCES organization_units(id),
    assignment_type   VARCHAR(32) NOT NULL DEFAULT 'SUBSTANTIVE', -- SUBSTANTIVE, ACTING, COMMITTEE, EXTERNAL_REVIEWER
    permissions       JSONB NOT NULL DEFAULT '[]'::jsonb,
    effective_from    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    effective_to      TIMESTAMPTZ,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE
);
CREATE INDEX idx_pos_assign_staff ON position_assignments(staff_id, is_active);

-- 6. Delegation (time-bound acting authority; never shares signing keys - Section 4 & 8.2)
CREATE TABLE delegations (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    delegator_staff_id  UUID NOT NULL REFERENCES staff_identities(id),
    delegate_staff_id   UUID NOT NULL REFERENCES staff_identities(id),
    position_id         UUID NOT NULL REFERENCES positions(id),
    reason              TEXT NOT NULL,
    approved_by_id      UUID REFERENCES staff_identities(id),
    scope               JSONB NOT NULL DEFAULT '{}'::jsonb,
    can_use_signing_key BOOLEAN NOT NULL DEFAULT FALSE CHECK (can_use_signing_key = FALSE), -- Enforced invariant
    starts_at           TIMESTAMPTZ NOT NULL,
    expires_at          TIMESTAMPTZ NOT NULL,
    revoked_at          TIMESTAMPTZ,
    revocation_reason   TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 7. Registry (central, departmental, section, offsite, special confidential - ORG-03)
CREATE TABLE registries (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    org_unit_id       UUID NOT NULL REFERENCES organization_units(id),
    code              VARCHAR(64) NOT NULL UNIQUE,
    name              VARCHAR(255) NOT NULL,
    registry_type     VARCHAR(64) NOT NULL, -- COUNTY_CENTRAL, DEPARTMENTAL, SECTION, SUBCOUNTY, OFFSITE, CONFIDENTIAL
    location          VARCHAR(255),
    duty_position_ids UUID[] NOT NULL DEFAULT ARRAY[]::UUID[],
    status            VARCHAR(32) NOT NULL DEFAULT 'ACTIVE'
);

-- -----------------------------------------------------------------------------
-- 2. FILE PLAN, RECORDS, DOSSIERS & LIFECYCLE (Section 5, 6.3, 6.5, Appendix A)
-- -----------------------------------------------------------------------------

-- 8. RecordCategory (hierarchical file plan - REC-01)
CREATE TABLE record_categories (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    parent_id         UUID REFERENCES record_categories(id),
    code              VARCHAR(64) NOT NULL UNIQUE,
    name              VARCHAR(255) NOT NULL,
    description       TEXT,
    default_retention_id UUID,
    owning_unit_id    UUID REFERENCES organization_units(id)
);

-- 9. Classification (security sensitivity & handling rules)
CREATE TABLE classifications (
    id                     UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    code                   VARCHAR(64) NOT NULL UNIQUE, -- PUBLIC, INTERNAL, CONFIDENTIAL, RESTRICTED, SEALED_HR
    label                  VARCHAR(128) NOT NULL,
    sensitivity_level      INTEGER NOT NULL, -- 0..4
    handling_restrictions  JSONB NOT NULL DEFAULT '{}'::jsonb,
    requires_mfa           BOOLEAN NOT NULL DEFAULT FALSE,
    allow_mobile_view      BOOLEAN NOT NULL DEFAULT FALSE,
    lawful_basis           VARCHAR(255)
);

-- 10. RetentionRule (REC-08, GOV-01)
CREATE TABLE retention_rules (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    code                 VARCHAR(64) NOT NULL UNIQUE,
    name                 VARCHAR(255) NOT NULL,
    authority_reference  VARCHAR(255) NOT NULL, -- e.g. KNADS Cap 19 Schedule
    trigger_event        VARCHAR(64) NOT NULL,  -- DECLARATION, CLOSURE, SEPARATION, CONTRACT_END
    active_years         INTEGER NOT NULL,
    semi_active_years    INTEGER NOT NULL DEFAULT 0,
    final_disposition    VARCHAR(32) NOT NULL   -- PERMANENT_ARCHIVE, REVIEW, AUTHORIZED_DESTRUCTION
);

-- 11. CaseFile (stable dossier container; supports sealed subfolders - HR-01/02)
CREATE TABLE case_files (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    file_reference       VARCHAR(128) NOT NULL UNIQUE,
    legacy_reference     VARCHAR(128),
    title                VARCHAR(500) NOT NULL,
    dossier_type         VARCHAR(64) NOT NULL, -- CORRESPONDENCE, STAFF_PENSION, LEGAL, FINANCE, PROCUREMENT, LANDS, PROJECT, ATI_REQUEST
    category_id          UUID REFERENCES record_categories(id),
    classification_id    UUID NOT NULL REFERENCES classifications(id),
    owning_unit_id       UUID NOT NULL REFERENCES organization_units(id),
    registry_id          UUID REFERENCES registries(id),
    subject_entity_ref   VARCHAR(128), -- e.g., Employee payroll #, Parcel ID, Contract #
    is_sealed_compartment BOOLEAN NOT NULL DEFAULT FALSE,
    parent_case_id       UUID REFERENCES case_files(id), -- Sealed subfolders (disciplinary, medical, payroll)
    status               VARCHAR(32) NOT NULL DEFAULT 'OPEN', -- OPEN, CLOSED, ARCHIVED, DISPOSED
    opened_at            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    closed_at            TIMESTAMPTZ
);

-- 12. FileVolume
CREATE TABLE file_volumes (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    case_file_id      UUID NOT NULL REFERENCES case_files(id),
    volume_number     INTEGER NOT NULL,
    volume_reference  VARCHAR(128) NOT NULL UNIQUE,
    status            VARCHAR(32) NOT NULL DEFAULT 'OPEN', -- OPEN, CLOSED
    opened_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    closed_at         TIMESTAMPTZ,
    UNIQUE (case_file_id, volume_number)
);

-- 13. Document (editable work product until formally declared a record)
CREATE TABLE documents (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_reference   VARCHAR(128) NOT NULL UNIQUE,
    case_file_id         UUID NOT NULL REFERENCES case_files(id),
    volume_id            UUID REFERENCES file_volumes(id),
    title                VARCHAR(500) NOT NULL,
    document_type        VARCHAR(64) NOT NULL, -- LETTER, MEMO, MINUTE_SHEET, INVOICE, CONTRACT, PENSION_FORM, REDACTED_COPY
    classification_id    UUID NOT NULL REFERENCES classifications(id),
    owning_unit_id       UUID NOT NULL REFERENCES organization_units(id),
    created_by_staff_id  UUID NOT NULL REFERENCES staff_identities(id),
    checked_out_by       UUID REFERENCES staff_identities(id),
    is_locked            BOOLEAN NOT NULL DEFAULT FALSE,
    is_record            BOOLEAN NOT NULL DEFAULT FALSE,
    source_document_id   UUID REFERENCES documents(id), -- Derivative/redacted copy linkage (GOV-03, PDF-05)
    is_redacted_copy     BOOLEAN NOT NULL DEFAULT FALSE,
    lifecycle_state      VARCHAR(64) NOT NULL DEFAULT 'DRAFT',
    created_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 14. DocumentVersion (immutable binary object reference + SHA-256 digest)
CREATE TABLE document_versions (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id        UUID NOT NULL REFERENCES documents(id),
    version_number     INTEGER NOT NULL,
    object_key         VARCHAR(512) NOT NULL, -- External object store key (Section 11.2)
    file_name          VARCHAR(255) NOT NULL,
    mime_type          VARCHAR(128) NOT NULL,
    size_bytes         BIGINT NOT NULL,
    sha256_hash        CHAR(64) NOT NULL,
    is_pdfa_rendition  BOOLEAN NOT NULL DEFAULT FALSE,
    scan_status        VARCHAR(32) NOT NULL DEFAULT 'CLEAN', -- CLEAN, QUARANTINED, PENDING
    ocr_status         VARCHAR(32) NOT NULL DEFAULT 'PENDING',
    created_by_staff_id UUID NOT NULL REFERENCES staff_identities(id),
    change_note        TEXT,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (document_id, version_number)
);

-- 15. RecordDeclaration (authoritative immutable final evidence - REC-04)
CREATE TABLE record_declarations (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id           UUID NOT NULL UNIQUE REFERENCES documents(id),
    declared_version_id   UUID NOT NULL REFERENCES document_versions(id),
    record_reference      VARCHAR(128) NOT NULL UNIQUE,
    declared_by_staff_id  UUID NOT NULL REFERENCES staff_identities(id),
    declared_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    integrity_sha256      CHAR(64) NOT NULL,
    retention_rule_id     UUID NOT NULL REFERENCES retention_rules(id),
    retention_due_at      TIMESTAMPTZ,
    custodian_unit_id     UUID NOT NULL REFERENCES organization_units(id),
    is_immutable          BOOLEAN NOT NULL DEFAULT TRUE CHECK (is_immutable = TRUE)
);

-- 16. RecordMetadata (Appendix A minimum metadata families)
CREATE TABLE record_metadata (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id        UUID NOT NULL UNIQUE REFERENCES documents(id),
    business_context   JSONB NOT NULL DEFAULT '{}'::jsonb,
    capture_provenance JSONB NOT NULL DEFAULT '{}'::jsonb,
    correspondence     JSONB NOT NULL DEFAULT '{}'::jsonb,
    classification_ext JSONB NOT NULL DEFAULT '{}'::jsonb,
    lifecycle_ext      JSONB NOT NULL DEFAULT '{}'::jsonb,
    provenance_history JSONB NOT NULL DEFAULT '[]'::jsonb,
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- -----------------------------------------------------------------------------
-- 3. PHYSICAL & HYBRID FILE TRACKING (Section 6.9)
-- -----------------------------------------------------------------------------

-- 17. PhysicalAsset
CREATE TABLE physical_assets (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    barcode               VARCHAR(128) NOT NULL UNIQUE,
    case_file_id          UUID REFERENCES case_files(id),
    volume_id             UUID REFERENCES file_volumes(id),
    paper_reference       VARCHAR(128) NOT NULL,
    building              VARCHAR(128) NOT NULL,
    room                  VARCHAR(128) NOT NULL,
    shelf                 VARCHAR(128) NOT NULL,
    box                   VARCHAR(128),
    custodian_position_id UUID NOT NULL REFERENCES positions(id),
    current_holder_id     UUID REFERENCES staff_identities(id),
    digitization_status   VARCHAR(64) NOT NULL DEFAULT 'NOT_SCANNED', -- NOT_SCANNED, IN_PROGRESS, QC_PASSED, LINKED
    status                VARCHAR(32) NOT NULL DEFAULT 'IN_REGISTRY', -- IN_REGISTRY, ON_LOAN, IN_TRANSIT, OVERDUE, MISSING, ARCHIVED
    loan_due_at           TIMESTAMPTZ,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 18. PhysicalMovement
CREATE TABLE physical_movements (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    physical_asset_id   UUID NOT NULL REFERENCES physical_assets(id),
    movement_type       VARCHAR(32) NOT NULL, -- CHECKOUT, HANDOVER, RECEIPT, TRANSFER, RETURN, INVENTORY_AUDIT, EXCEPTION
    from_staff_id       UUID REFERENCES staff_identities(id),
    to_staff_id         UUID REFERENCES staff_identities(id),
    from_location       VARCHAR(255),
    to_location         VARCHAR(255),
    acknowledged_at     TIMESTAMPTZ,
    due_at              TIMESTAMPTZ,
    notes               TEXT,
    recorded_at         TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- -----------------------------------------------------------------------------
-- 4. WORKFLOW ENGINE, ROUTING & MINUTES (Section 6.4, 7, Appendix B)
-- -----------------------------------------------------------------------------

-- 19. WorkflowDefinition (versioned, configurable without code changes - AT-15)
CREATE TABLE workflow_definitions (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    code              VARCHAR(64) NOT NULL,
    version           INTEGER NOT NULL DEFAULT 1,
    name              VARCHAR(255) NOT NULL,
    department_unit_id UUID REFERENCES organization_units(id),
    workflow_mode     VARCHAR(32) NOT NULL DEFAULT 'SERIAL', -- SERIAL, PARALLEL, CONDITIONAL, CONSENSUS, QUORUM, AD_HOC
    stages            JSONB NOT NULL, -- Ordered stage definitions with role/position targets & SLAs
    allowed_states    TEXT[] NOT NULL,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    created_by        UUID REFERENCES staff_identities(id),
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (code, version)
);

-- 20. WorkflowInstance
CREATE TABLE workflow_instances (
    id                      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    workflow_definition_id  UUID NOT NULL REFERENCES workflow_definitions(id),
    case_file_id            UUID NOT NULL REFERENCES case_files(id),
    document_id             UUID REFERENCES documents(id),
    current_state           VARCHAR(64) NOT NULL DEFAULT 'REGISTERED', -- Appendix B states
    parallel_flags          TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],   -- ON_HOLD, LEGAL_HOLD, ESCALATED, etc.
    current_stage_index     INTEGER NOT NULL DEFAULT 0,
    priority                VARCHAR(32) NOT NULL DEFAULT 'NORMAL',     -- NORMAL, HIGH, URGENT
    sla_due_at              TIMESTAMPTZ,
    sla_paused_at           TIMESTAMPTZ,
    started_by_staff_id     UUID NOT NULL REFERENCES staff_identities(id),
    started_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    completed_at            TIMESTAMPTZ
);

-- 21. Task (assigned to position/queue so transfers never break continuity - AT-04)
CREATE TABLE tasks (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    workflow_instance_id  UUID NOT NULL REFERENCES workflow_instances(id),
    stage_name            VARCHAR(128) NOT NULL,
    sender_staff_id       UUID REFERENCES staff_identities(id),
    intended_position_id  UUID NOT NULL REFERENCES positions(id),
    actual_staff_id       UUID REFERENCES staff_identities(id),
    delegated_via_id      UUID REFERENCES delegations(id),
    secretariat_triage_by UUID REFERENCES staff_identities(id), -- WF-07 without impersonation
    status                VARCHAR(32) NOT NULL DEFAULT 'PENDING', -- PENDING, ACKNOWLEDGED, IN_PROGRESS, COMPLETED, RECALLED, ESCALATED
    sent_at               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    acknowledged_at       TIMESTAMPTZ,
    due_at                TIMESTAMPTZ,
    completed_at          TIMESTAMPTZ,
    restricted_cover_only BOOLEAN NOT NULL DEFAULT FALSE
);

-- 22. TaskDecision (WF-03 & WF-08 handoff record)
CREATE TABLE task_decisions (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id           UUID NOT NULL REFERENCES tasks(id),
    actor_staff_id    UUID NOT NULL REFERENCES staff_identities(id),
    actor_position_id UUID NOT NULL REFERENCES positions(id),
    action            VARCHAR(64) NOT NULL, -- RECEIVE, ACKNOWLEDGE, MINUTE, ASSIGN, REVIEW, RECOMMEND, ENDORSE, APPROVE, REJECT, REQUEST_INFO, SIGN, DISPATCH, CLOSE, ARCHIVE
    remarks           TEXT,
    next_position_id  UUID REFERENCES positions(id),
    decided_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 23. Comment/Minute (PDF-03 private annotations, workflow minutes, official endorsements)
CREATE TABLE comments_minutes (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    case_file_id      UUID NOT NULL REFERENCES case_files(id),
    document_id       UUID REFERENCES documents(id),
    task_id           UUID REFERENCES tasks(id),
    author_staff_id   UUID NOT NULL REFERENCES staff_identities(id),
    author_position_id UUID REFERENCES positions(id),
    entry_type        VARCHAR(32) NOT NULL, -- MINUTE, PRIVATE_ANNOTATION, STICKY_NOTE, OFFICIAL_ENDORSEMENT
    visibility        VARCHAR(32) NOT NULL DEFAULT 'WORKFLOW', -- PRIVATE, WORKFLOW, OFFICIAL
    body              TEXT NOT NULL,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- -----------------------------------------------------------------------------
-- 5. ACCESS GRANTS, APPROVALS, SIGNING, STAMPS & DISPATCH (Section 8, 9, 6.10)
-- -----------------------------------------------------------------------------

-- 24. AccessGrant (purposeful, time-bounded, break-glass or selective sharing)
CREATE TABLE access_grants (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    resource_type      VARCHAR(32) NOT NULL, -- CASE_FILE, DOCUMENT, FOLDER
    resource_id        UUID NOT NULL,
    grantee_staff_id   UUID NOT NULL REFERENCES staff_identities(id),
    granted_by_id      UUID NOT NULL REFERENCES staff_identities(id),
    purpose            TEXT NOT NULL,
    permissions        TEXT[] NOT NULL, -- VIEW_METADATA, VIEW_CONTENT, DOWNLOAD, PRINT, ANNOTATE
    is_break_glass     BOOLEAN NOT NULL DEFAULT FALSE,
    starts_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at         TIMESTAMPTZ NOT NULL,
    revoked_at         TIMESTAMPTZ
);

-- 25. Approval (distinct from cryptographic signature - SIG-01, AT-05)
CREATE TABLE approvals (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id         UUID NOT NULL REFERENCES documents(id),
    document_version_id UUID NOT NULL REFERENCES document_versions(id),
    approver_staff_id   UUID NOT NULL REFERENCES staff_identities(id),
    approver_position_id UUID NOT NULL REFERENCES positions(id),
    delegation_id       UUID REFERENCES delegations(id),
    decision            VARCHAR(32) NOT NULL, -- RECOMMENDED, ENDORSED, APPROVED, REJECTED
    comments            TEXT,
    approved_at         TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 26. Signature (certificate-based digital signature & verification evidence - SIG-02..09)
CREATE TABLE signatures (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id           UUID NOT NULL REFERENCES documents(id),
    document_version_id   UUID NOT NULL REFERENCES document_versions(id),
    signer_staff_id       UUID NOT NULL REFERENCES staff_identities(id),
    signer_position_id    UUID NOT NULL REFERENCES positions(id),
    signature_level       VARCHAR(32) NOT NULL, -- VISUAL_ESIGN, ADVANCED_PKI_GOVCA
    signing_order         INTEGER NOT NULL DEFAULT 1,
    document_sha256       CHAR(64) NOT NULL,
    signature_value       TEXT NOT NULL,
    certificate_serial    VARCHAR(255),
    certificate_issuer    VARCHAR(255),
    revocation_status     VARCHAR(64) NOT NULL DEFAULT 'VALID',
    trusted_timestamp     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    verification_code     VARCHAR(64) NOT NULL UNIQUE, -- Public-safe QR verification code (SIG-08)
    mfa_verified          BOOLEAN NOT NULL DEFAULT TRUE,
    workflow_reference    UUID REFERENCES workflow_instances(id)
);

-- 27. Stamp (business notation + verifiable authorization link - SIG-05/06)
CREATE TABLE stamps (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id           UUID NOT NULL REFERENCES documents(id),
    document_version_id   UUID NOT NULL REFERENCES document_versions(id),
    stamp_type            VARCHAR(64) NOT NULL, -- RECEIVED, APPROVED, PAID, CERTIFIED, COUNTY_SEAL
    applied_by_staff_id   UUID NOT NULL REFERENCES staff_identities(id),
    applied_position_id   UUID NOT NULL REFERENCES positions(id),
    authorization_hash    CHAR(64) NOT NULL,
    reference_overprint   VARCHAR(128),
    applied_at            TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 28. Dispatch (tamper-evident outgoing dispatch register - COM-02)
CREATE TABLE dispatches (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    dispatch_reference    VARCHAR(128) NOT NULL UNIQUE,
    case_file_id          UUID NOT NULL REFERENCES case_files(id),
    document_id           UUID NOT NULL REFERENCES documents(id),
    document_version_id   UUID NOT NULL REFERENCES document_versions(id),
    channel               VARCHAR(64) NOT NULL, -- COURIER, EMAIL, EXTERNAL_PORTAL, HAND_DELIVERY, INTER_OFFICE
    addressee             VARCHAR(255) NOT NULL,
    dispatching_staff_id  UUID NOT NULL REFERENCES staff_identities(id),
    delivery_proof        JSONB NOT NULL DEFAULT '{}'::jsonb,
    dispatched_at         TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- -----------------------------------------------------------------------------
-- 6. GOVERNANCE, LEGAL HOLD, DISPOSAL, AUDIT, INTEGRATIONS & SEARCH
-- -----------------------------------------------------------------------------

-- 29. LegalHold (blocks deletion/disposal - GOV-02, AT-08)
CREATE TABLE legal_holds (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    hold_reference     VARCHAR(128) NOT NULL UNIQUE,
    target_type        VARCHAR(32) NOT NULL, -- CASE_FILE, DOCUMENT, RECORD
    target_id          UUID NOT NULL,
    reason             TEXT NOT NULL,
    authority_type     VARCHAR(64) NOT NULL, -- LITIGATION, INVESTIGATION, AUDIT, PRESERVATION_NOTICE
    placed_by_staff_id UUID NOT NULL REFERENCES staff_identities(id),
    placed_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    released_by_id     UUID REFERENCES staff_identities(id),
    released_at        TIMESTAMPTZ,
    is_active          BOOLEAN NOT NULL DEFAULT TRUE
);

-- 30. DisposalAuthority (dual-control authorized destruction/archival - GOV-01)
CREATE TABLE disposal_authorities (
    id                    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    certificate_number    VARCHAR(128) NOT NULL UNIQUE,
    record_declaration_id UUID NOT NULL REFERENCES record_declarations(id),
    action                VARCHAR(32) NOT NULL, -- ARCHIVAL_TRANSFER, AUTHORIZED_DESTRUCTION
    appraisal_notes       TEXT NOT NULL,
    proposed_by_id        UUID NOT NULL REFERENCES staff_identities(id),
    approved_by_id        UUID NOT NULL REFERENCES staff_identities(id), -- Dual control (Section 10)
    executed_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    preservation_digest   CHAR(64) NOT NULL
);

-- 31. AuditEvent (append-only hash-chained tamper-evident log - Section 10, AT-14)
CREATE TABLE audit_events (
    seq_no            BIGSERIAL PRIMARY KEY,
    id                UUID NOT NULL UNIQUE DEFAULT gen_random_uuid(),
    actor_staff_id    UUID REFERENCES staff_identities(id),
    actor_position_id UUID REFERENCES positions(id),
    source_ip         VARCHAR(64),
    action            VARCHAR(128) NOT NULL,
    resource_type     VARCHAR(64) NOT NULL,
    resource_id       VARCHAR(128),
    resource_version  INTEGER,
    result            VARCHAR(32) NOT NULL, -- ALLOW, DENY, SUCCESS, FAILURE, QUARANTINED
    reason            TEXT,
    details           JSONB NOT NULL DEFAULT '{}'::jsonb,
    prev_hash         CHAR(64) NOT NULL,
    event_hash        CHAR(64) NOT NULL,
    occurred_at       TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 32. IntegrationEvent (Section 12 outbox/idempotency/DLQ)
CREATE TABLE integration_events (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    system_name       VARCHAR(64) NOT NULL, -- EMAIL, HRIS, IFMIS, ECITIZEN, EDAMS_GIS, GOVCA, SMS, SIEM
    direction         VARCHAR(16) NOT NULL, -- INBOUND, OUTBOUND
    idempotency_key   VARCHAR(128) NOT NULL UNIQUE,
    payload           JSONB NOT NULL,
    status            VARCHAR(32) NOT NULL DEFAULT 'PENDING', -- PENDING, DELIVERED, RETRYING, DEAD_LETTER
    retry_count       INTEGER NOT NULL DEFAULT 0,
    last_error        TEXT,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 33. Notification (COM-01 metadata-only for SMS/WhatsApp)
CREATE TABLE notifications (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    recipient_staff_id UUID NOT NULL REFERENCES staff_identities(id),
    channel           VARCHAR(32) NOT NULL, -- INBOX, EMAIL, SMS_METADATA_ONLY
    subject           VARCHAR(255) NOT NULL,
    body_safe         TEXT NOT NULL, -- No confidential content for external channels
    related_entity_id UUID,
    is_read           BOOLEAN NOT NULL DEFAULT FALSE,
    sent_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 34. SearchIndexReference (SRC-01..04 security-trimmed index metadata)
CREATE TABLE search_index_references (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id       UUID NOT NULL UNIQUE REFERENCES documents(id),
    case_file_id      UUID NOT NULL REFERENCES case_files(id),
    owning_unit_id    UUID NOT NULL REFERENCES organization_units(id),
    classification_id UUID NOT NULL REFERENCES classifications(id),
    is_sealed         BOOLEAN NOT NULL DEFAULT FALSE,
    indexed_text      TEXT,
    ocr_quality_score NUMERIC(5,2),
    synonyms_tokens   TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[], -- English/Kiswahili terms (SRC-03)
    indexed_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

