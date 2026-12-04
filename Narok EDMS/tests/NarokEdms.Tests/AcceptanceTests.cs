using System.Text;
using NarokEdms.Application.Policy;
using NarokEdms.Application.Services;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;
using TaskStatus = NarokEdms.Domain.Enums.TaskStatus;
using NarokEdms.Infrastructure.Integrations;
using NarokEdms.Infrastructure.Persistence;
using NarokEdms.Infrastructure.Storage;
using Xunit;

namespace NarokEdms.Tests;

/// <summary>
/// Automated Verification Suite for ALL 15 Non-Negotiable Acceptance Tests (AT-01 through AT-15)
/// customized for Narok County Government ICT Industrial Attachment EDRMS.
/// </summary>
public sealed class AcceptanceTests
{
    private sealed record TestHarness(
        InMemoryEdmsStore Store,
        LocalObjectStore ObjectStore,
        AuditService Audit,
        AccessControlEngine Policy,
        OrganizationService Org,
        RegistryService Registry,
        RecordsService Records,
        WorkflowService Workflows,
        SigningService Signing,
        PhysicalFileService Physical,
        SearchAndAnalyticsService Search,
        SeedContext Seed);

    private static TestHarness CreateHarness()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "narok-ict-att-tests", Guid.NewGuid().ToString("N"));
        var store = new InMemoryEdmsStore();
        var objectStore = new LocalObjectStore(Path.Combine(tempRoot, "objects"), Path.Combine(tempRoot, "quarantine"));
        var pki = new GovCaPkiAdapter();
        var audit = new AuditService(store);
        var policy = new AccessControlEngine(store);
        var org = new OrganizationService(store, audit);
        var registry = new RegistryService(store, objectStore, audit);
        var records = new RecordsService(store, objectStore, policy, audit);
        var workflows = new WorkflowService(store, policy, audit);
        var signing = new SigningService(store, objectStore, pki, audit);
        var physical = new PhysicalFileService(store, audit);
        var search = new SearchAndAnalyticsService(store, objectStore, policy, audit);
        var seed = NarokCountySeedData.Seed(store, org, registry, records, workflows, physical);

        return new TestHarness(store, objectStore, audit, policy, org, registry, records, workflows, signing, physical, search, seed);
    }

    [Fact]
    public void AT01_UnlimitedDepthHierarchy_CreateSixPlusNestedIctAttachmentUnits_MoveAndRename_RetainsHistory()
    {
        var h = CreateHarness();
        // Add level 6 & 7 under ICT Attachment Registry: Intake Desk -> Logbook Verification Sub-Desk
        var desk = h.Org.CreateUnit(h.Seed.AttachmentRegistryUnitId, OrgUnitType.Desk, "NCG-ICT-ATT-DESK", "ICT Attachee Intake Desk", "ICT Wing Room 105", h.Seed.SystemAdminStaffId);
        var subDesk = h.Org.CreateUnit(desk.Id, OrgUnitType.Custom, "NCG-ICT-ATT-LOG", "Logbook & University Assessment Sub-Desk", "ICT Wing Room 105B", h.Seed.SystemAdminStaffId);

        Assert.True(h.Org.GetUnitDepth(subDesk.Id) >= 7);

        var updated = h.Org.MoveAndRenameUnit(desk.Id, h.Seed.AttachmentSectionUnitId, "Central ICT Attachment Onboarding Desk", "2026 ICT Attachment Unit Alignment", h.Seed.SystemAdminStaffId);

        Assert.Equal("Central ICT Attachment Onboarding Desk", updated.Name);
        Assert.Equal(h.Seed.AttachmentSectionUnitId, updated.ParentId);
        Assert.Contains(updated.ChangeHistory, c => c.Action == "MOVED");
        Assert.Contains(updated.ChangeHistory, c => c.Action == "RENAMED");
    }

    [Fact]
    public void AT02_SensitiveAttacheePersonalFile_OrdinaryHelpdeskAndIctAdmin_CannotSearchPreviewOrDownload()
    {
        var h = CreateHarness();

        // Ordinary ICT Helpdesk officer cannot discover sealed attachee National ID / Medical / NITA file
        var ordinaryHits = h.Search.Search("NITA", h.Seed.OrdinaryOfficerStaffId, mfaVerified: true);
        Assert.DoesNotContain(ordinaryHits, x => x.DocumentId == h.Seed.SampleSealedDocumentId);

        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Records.AccessDocument(h.Seed.SampleSealedDocumentId, new AccessContext(h.Seed.OrdinaryOfficerStaffId, "VIEW_CONTENT", MfaVerified: true)));

        // ICT Platform Admin also denied sealed attachee personal data (Section 4 & 8)
        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Records.AccessDocument(h.Seed.SampleSealedDocumentId, new AccessContext(h.Seed.SystemAdminStaffId, "VIEW_CONTENT", MfaVerified: true)));

        // Authorized Attachee Confidential Custodian with MFA succeeds
        var (_, _, bytes) = h.Records.AccessDocument(h.Seed.SampleSealedDocumentId, new AccessContext(h.Seed.ConfidentialCustodianStaffId, "VIEW_CONTENT", MfaVerified: true));
        Assert.NotNull(bytes);
    }

    [Fact]
    public void AT03_AttachmentApplicationRouting_TracksEveryHandoffActorAndTime()
    {
        var h = CreateHarness();

        var receipt = h.Registry.RegisterIncoming(new IncomingCorrespondenceRequest(
            h.Seed.IntakeRegistryId, h.Seed.AttachmentSectionUnitId, IntakeChannel.WalkInMail,
            "JKUAT School of Computing", "Director of ICT, Narok County", "ICT Attachment Application — Mercy Chebet",
            "JKUAT/SCIT/2026/112", SensitivityLevel.Internal, false, "NORMAL",
            "jkuat-intro-letter.txt", "text/plain", Encoding.UTF8.GetBytes("University introduction letter for 12-week ICT attachment."), null,
            h.Seed.RegistryOfficerStaffId));

        var (instance, dirTask) = h.Workflows.StartWorkflow("WF-ICT-ATT-APP", receipt.CaseFile.Id, receipt.Document.Id, h.Seed.RegistryOfficerStaffId);

        // Secretariat triages without impersonating Director ICT (WF-07)
        h.Workflows.SecretariatTriage(dirTask.Id, h.Seed.SecretariatStaffId, "Verified university introduction letter & insurance cover.");
        Assert.Equal(h.Seed.SecretariatStaffId, dirTask.SecretariatTriageByStaffId);

        // Director ICT minutes to Attachment Coordinator
        var (_, coordTask) = h.Workflows.ActOnTask(dirTask.Id, h.Seed.DirectorIctStaffId, WorkflowAction.Minute, "Coordinator: Verify slot availability in Digital Systems Unit.");
        Assert.NotNull(coordTask);
        Assert.Equal(h.Seed.AttachmentCoordinatorPosId, coordTask!.IntendedPositionId);

        // Coordinator allocates unit & recommends placement
        var (_, signTask) = h.Workflows.ActOnTask(coordTask.Id, h.Seed.CoordinatorStaffId, WorkflowAction.Recommend, "Allocated to Digital Systems Unit; placement letter drafted.");
        Assert.NotNull(signTask);

        // Director ICT approves for signing & routes to Registry
        var (_, dispatchTask) = h.Workflows.ActOnTask(signTask!.Id, h.Seed.DirectorIctStaffId, WorkflowAction.Approve, "Placement letter approved for dispatch.");
        Assert.NotNull(dispatchTask);

        // Registry dispatches placement letter and closes intake
        h.Workflows.ActOnTask(dispatchTask!.Id, h.Seed.RegistryOfficerStaffId, WorkflowAction.Close, "Placement letter dispatched to student & university.");

        var handoffs = h.Store.TaskDecisions.Where(d => d.WorkflowInstanceId == instance.Id).ToList();
        Assert.True(handoffs.Count >= 5);
        Assert.Equal(WorkflowState.Closed, instance.CurrentState);
    }

    [Fact]
    public void AT04_StaffTransferAndActing_WorkflowStaysWithPositionQueue_ExpiredDelegateLosesAccessImmediately()
    {
        var h = CreateHarness();
        var (_, task) = h.Workflows.StartWorkflow("WF-ICT-ATT-LOGBOOK", h.Store.CaseFiles.First().Id, h.Seed.SampleApplicationDocumentId, h.Seed.RegistryOfficerStaffId);

        var start = DateTimeOffset.UtcNow.AddMinutes(-5);
        var expiry = DateTimeOffset.UtcNow.AddHours(1);
        var delegation = h.Org.CreateDelegation(
            h.Seed.SupervisorDsuStaffId, h.Seed.RegistryOfficerStaffId, task.IntendedPositionId,
            "Acting Digital Systems Supervisor cover during workshop", start, expiry, h.Seed.DirectorIctStaffId);

        Assert.False(delegation.CanUseDelegatorSigningKey);
        Assert.Contains(h.Workflows.GetInboxForStaff(h.Seed.RegistryOfficerStaffId, DateTimeOffset.UtcNow), t => t.Id == task.Id);

        var afterExpiry = expiry.AddSeconds(1);
        Assert.DoesNotContain(h.Workflows.GetInboxForStaff(h.Seed.RegistryOfficerStaffId, afterExpiry), t => t.Id == task.Id);
        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Workflows.ActOnTask(task.Id, h.Seed.RegistryOfficerStaffId, WorkflowAction.Approve, "Expired attempt", evaluatedAt: afterExpiry));

        h.Org.TransferStaffPosition(h.Seed.SupervisorDsuStaffId, task.IntendedPositionId, h.Seed.SupervisorInfraPosId, h.Seed.SystemAdminStaffId, "Unit rotation");
        Assert.Equal(TaskStatus.Pending, task.Status);
    }

    [Fact]
    public void AT05_ApprovalVersusSign_DistinctCoordinatorApprovalAndDirectorIctPkiCertificate()
    {
        var h = CreateHarness();

        var approval = h.Signing.RecordInternalApproval(
            h.Seed.SampleApplicationDocumentId, h.Seed.CoordinatorStaffId, h.Seed.AttachmentCoordinatorPosId,
            ApprovalDecision.Approved, "Placement eligibility endorsed by ICT Attachment Coordinator.");

        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Signing.SignWithCertificate(h.Seed.SampleApplicationDocumentId, h.Seed.DirectorIctStaffId, h.Seed.DirectorIctPosId, mfaVerified: false));

        var sig = h.Signing.SignWithCertificate(
            h.Seed.SampleApplicationDocumentId, h.Seed.DirectorIctStaffId, h.Seed.DirectorIctPosId, mfaVerified: true);

        Assert.Equal(ApprovalDecision.Approved, approval.Decision);
        Assert.Equal(SignatureLevel.AdvancedCertificatePki, sig.SignatureLevel);

        var publicCheck = h.Signing.VerifyPublicCode(sig.PublicVerificationCode);
        Assert.True(publicCheck.Found);
        Assert.True(publicCheck.SignatureValid);
        Assert.True(publicCheck.IntegrityIntact);
    }

    [Fact]
    public void AT06_TamperAttempt_ModifiedSignedPlacementLetterInvalidatesRsaSignature_MasterUnchanged()
    {
        var h = CreateHarness();
        var sig = h.Signing.SignWithCertificate(h.Seed.SampleApplicationDocumentId, h.Seed.DirectorIctStaffId, h.Seed.DirectorIctPosId, mfaVerified: true);
        var decl = h.Records.DeclareRecord(h.Seed.SampleApplicationDocumentId, h.Store.RetentionRules.Last().Id, h.Seed.RecordsAdminStaffId);

        var tamperedBytes = Encoding.UTF8.GetBytes("TAMPERED ICT ATTACHMENT COMPLETION CERTIFICATE!");
        var verifyResult = h.Signing.VerifySignedBytes(sig.Id, tamperedBytes);
        Assert.False(verifyResult.IsValid);
        Assert.False(verifyResult.DigestMatches);

        // Verify real RSA-2048 cryptographic rejection on forged signature bytes
        var originalSigVal = sig.SignatureValue;
        sig.SignatureValue = Convert.ToBase64String(Encoding.UTF8.GetBytes("FORGED_RSA_SIGNATURE_BYTES"));
        var originalDocVer = h.Store.DocumentVersions.First(v => v.Id == sig.DocumentVersionId);
        var originalBytes = h.ObjectStore.Retrieve(originalDocVer.ObjectKey)!;
        Assert.False(h.Signing.VerifySignedBytes(sig.Id, originalBytes).IsValid);
        sig.SignatureValue = originalSigVal;

        Assert.Throws<InvalidOperationException>(() =>
            h.Records.CheckInNewVersion(h.Seed.SampleApplicationDocumentId, "tamper.txt", "text/plain", tamperedBytes, "Overwrite attempt", h.Seed.SystemAdminStaffId));
        Assert.Equal(sig.DocumentSha256, decl.IntegritySha256);
    }

    [Fact]
    public void AT07_PhysicalFileControl_AttacheeFolderBarcodeCheckoutOverdueAndReturn()
    {
        var h = CreateHarness();
        var barcode = h.Seed.SamplePhysicalBarcode;

        h.Physical.CheckoutByBarcode(barcode, h.Seed.ConfidentialCustodianStaffId, h.Seed.SupervisorDsuStaffId,
            "Digital Systems Unit — ICT Lab 01", DateTimeOffset.UtcNow.AddDays(-2), "University assessor physical logbook inspection");

        var overdue = h.Physical.FlagOverdueLoans();
        Assert.Contains(overdue, a => a.Barcode == barcode && a.Status == PhysicalAssetStatus.Overdue);

        h.Physical.ReturnByBarcode(barcode, h.Seed.ConfidentialCustodianStaffId, "Returned to ICT Registry Strongroom");
        var history = h.Physical.GetCustodyHistory(barcode);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public void AT08_RecordLifecycle_DeclareRetentionLegalHoldAndDualControlDisposition()
    {
        var h = CreateHarness();
        var declaration = h.Records.DeclareRecord(h.Seed.SampleApplicationDocumentId, h.Store.RetentionRules.First().Id, h.Seed.RecordsAdminStaffId);
        var hold = h.Records.PlaceLegalHold("DOCUMENT", h.Seed.SampleApplicationDocumentId, LegalHoldAuthority.ActiveAudit,
            "County Internal Audit — ICT Attachment Verification", h.Seed.DpoAuditorStaffId);

        Assert.Throws<InvalidOperationException>(() =>
            h.Records.ExecuteAuthorizedDisposition(declaration.Id, DisposalAction.AuthorizedDestruction,
                "Retention expired", h.Seed.RecordsAdminStaffId, h.Seed.DirectorIctStaffId));

        h.Records.ReleaseLegalHold(hold.Id, h.Seed.DpoAuditorStaffId, "Audit complete");

        Assert.Throws<InvalidOperationException>(() =>
            h.Records.ExecuteAuthorizedDisposition(declaration.Id, DisposalAction.AuthorizedDestruction,
                "Self-approval blocked", h.Seed.RecordsAdminStaffId, h.Seed.RecordsAdminStaffId));

        var cert = h.Records.ExecuteAuthorizedDisposition(declaration.Id, DisposalAction.AuthorizedDestruction,
            "KNADS Cap 19 authorized destruction", h.Seed.RecordsAdminStaffId, h.Seed.DirectorIctStaffId);
        Assert.StartsWith("DISP-", cert.CertificateNumber);
        Assert.True(declaration.IsDisposed);
    }

    [Fact]
    public void AT09_MaliciousUpload_QuarantinedAndLoggedWithoutPreviewExposure()
    {
        var h = CreateHarness();
        var eicar = Encoding.ASCII.GetBytes("X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");

        Assert.Throws<InvalidOperationException>(() =>
            h.Records.UploadDocument(h.Store.CaseFiles.First().Id, "Infected Attachee CV", "APPLICATION",
                "infected-cv.pdf", "application/pdf", eicar, h.Seed.RegistryOfficerStaffId));

        Assert.NotEmpty(h.ObjectStore.ListQuarantinedFiles());
        Assert.Contains(h.Store.AuditEvents, e => e.Action == "MALICIOUS_UPLOAD_QUARANTINED" && e.Result == AuditResult.Quarantined);
    }

    [Fact]
    public void AT10_BulkMigration_ReconcilesLegacyAttachmentArchiveWithQaThreshold()
    {
        var h = CreateHarness();
        var goodBytes = Encoding.UTF8.GetBytes("Digitized 300 PPI 2025 ICT Attachment Register Page 1.");
        var badQaBytes = Encoding.UTF8.GetBytes("Low quality scanned logbook.");

        var batch = new List<LegacyMigrationItem>
        {
            new("ICT-ATT-2025-001", "2025 ICT Attachment Register", "att-2025-001.txt", "text/plain", goodBytes, h.ObjectStore.ComputeSha256(goodBytes), 99.3, SensitivityLevel.Internal),
            new("ICT-ATT-2025-002", "Checksum Mismatch Scan", "att-2025-002.txt", "text/plain", goodBytes, "0000deadbeef", 99.5, SensitivityLevel.Internal),
            new("ICT-ATT-2025-003", "Blurry Logbook Scan", "att-2025-003.txt", "text/plain", badQaBytes, h.ObjectStore.ComputeSha256(badQaBytes), 92.0, SensitivityLevel.Internal)
        };

        var report = h.Records.RunBulkLegacyMigration(h.Store.CaseFiles.First().Id, batch, h.Seed.RecordsAdminStaffId);
        Assert.Equal(3, report.TotalSubmitted);
        Assert.Equal(1, report.ImportedCount);
        Assert.Equal(2, report.ExceptionCount);
        Assert.True(report.MeetsPilotQaThreshold);
    }

    [Fact]
    public void AT11_SecurityNegativeTests_NoLeakViaMobileOrExpiredAccessGrant()
    {
        var h = CreateHarness();

        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Records.AccessDocument(h.Seed.SampleSealedDocumentId,
                new AccessContext(h.Seed.ConfidentialCustodianStaffId, "VIEW_CONTENT", MfaVerified: true, IsMobileDevice: true)));

        var grant = h.Records.GrantPurposefulAccess("DOCUMENT", h.Seed.SampleSealedDocumentId,
            h.Seed.DirectorIctStaffId, h.Seed.ConfidentialCustodianStaffId, "Emergency medical verification", TimeSpan.FromMinutes(10));

        Assert.Throws<UnauthorizedAccessException>(() =>
            h.Records.AccessDocument(h.Seed.SampleSealedDocumentId,
                new AccessContext(h.Seed.DirectorIctStaffId, "VIEW_CONTENT", MfaVerified: true, EvaluatedAt: grant.ExpiresAt.AddSeconds(5))));
    }

    [Fact]
    public void AT12_BackupAndDr_TimedRestorePreservesIctAttachmentRecords()
    {
        var h = CreateHarness();
        var snapshotJson = h.Store.ExportBackupSnapshotJson();

        var alternateStore = new InMemoryEdmsStore();
        alternateStore.RestoreFromBackupSnapshotJson(snapshotJson);

        Assert.Equal(h.Store.Documents.Count, alternateStore.Documents.Count);
        Assert.Equal(h.Store.AuditEvents.Count, alternateStore.AuditEvents.Count);
    }

    [Fact]
    public void AT13_ExternalRelease_RedactedUniversityVerificationPreservesMasterIntact()
    {
        var h = CreateHarness();
        var (derivative, release) = h.Records.CreateRedactedExternalRelease(
            h.Seed.SampleSealedDocumentId,
            new[] { "39482011", "NITA-2026-884" },
            "Maasai Mara University Attachment Office (ATI Request)",
            DispatchChannel.ExternalPortal,
            h.Seed.DpoAuditorStaffId);

        var derivVersion = h.Store.DocumentVersions.First(v => v.DocumentId == derivative.Id);
        Assert.DoesNotContain("39482011", derivVersion.ExtractedText);
        Assert.Contains("[REDACTED-ATI-2016]", derivVersion.ExtractedText);
        Assert.True(release.IsExternalRelease);

        var (_, _, masterBytes) = h.Records.AccessDocument(
            h.Seed.SampleSealedDocumentId, new AccessContext(h.Seed.ConfidentialCustodianStaffId, "VIEW_CONTENT", MfaVerified: true));
        Assert.Contains("39482011", Encoding.UTF8.GetString(masterBytes!));
    }

    [Fact]
    public void AT14_AuditChain_DetectsAttemptedLogTampering()
    {
        var h = CreateHarness();
        Assert.True(h.Audit.VerifyChainIntegrity().IsIntact);

        var target = h.Store.AuditEvents[1];
        target.Reason = "ALTERED BY UNAUTHORIZED ACTOR";

        var verification = h.Audit.VerifyChainIntegrity();
        Assert.False(verification.IsIntact);
        Assert.Equal(target.SequenceNumber, verification.FirstTamperedSequence);
    }

    [Fact]
    public void AT15_UnitWorkflowEdit_ConfigureCybersecurityAttachmentExtensionWithoutCodeChanges()
    {
        var h = CreateHarness();
        var extDef = h.Workflows.RegisterWorkflowDefinition(
            "WF-ICT-ATT-EXTENSION",
            "ICT Attachment Duration Extension Approval",
            h.Seed.AttachmentSectionUnitId,
            WorkflowMode.Serial,
            new List<WorkflowStageDefinition>
            {
                new() { Order = 1, StageName = "Supervisor Extension Recommendation", TargetPositionCode = "POS-SUP-DSU", TargetWorkflowState = WorkflowState.Recommended, SlaHours = 24 },
                new() { Order = 2, StageName = "Director ICT Extension Approval", TargetPositionCode = "POS-DIR-ICT", TargetWorkflowState = WorkflowState.Approved, SlaHours = 24 }
            },
            h.Seed.RecordsAdminStaffId);

        var (instance, task) = h.Workflows.StartWorkflow("WF-ICT-ATT-EXTENSION", h.Store.CaseFiles.First().Id, h.Seed.SampleApplicationDocumentId, h.Seed.RegistryOfficerStaffId);
        Assert.Equal("WF-ICT-ATT-EXTENSION", extDef.Code);
        Assert.Equal(extDef.Id, instance.WorkflowDefinitionId);
        Assert.Equal("Supervisor Extension Recommendation", task.StageName);
    }
}
