using System.Text;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Services;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Infrastructure.Persistence;

public sealed record SeedContext(
    Guid CountyRootUnitId,
    Guid IctDeptUnitId,
    Guid IctDirectorateUnitId,
    Guid DigitalSystemsUnitId,
    Guid InfrastructureUnitId,
    Guid AttachmentSectionUnitId,
    Guid AttachmentRegistryUnitId,
    Guid IntakeRegistryId,
    Guid ConfidentialRegistryId,
    Guid DirectorIctPosId,
    Guid IctSecretariatPosId,
    Guid AttachmentCoordinatorPosId,
    Guid SupervisorDsuPosId,
    Guid SupervisorInfraPosId,
    Guid AttachmentRegistryClerkPosId,
    Guid ConfidentialCustodianPosId,
    Guid DirectorIctStaffId,
    Guid SecretariatStaffId,
    Guid CoordinatorStaffId,
    Guid SupervisorDsuStaffId,
    Guid RegistryOfficerStaffId,
    Guid ConfidentialCustodianStaffId,
    Guid OrdinaryOfficerStaffId,
    Guid SystemAdminStaffId,
    Guid RecordsAdminStaffId,
    Guid DpoAuditorStaffId,
    Guid SampleSealedDocumentId,
    Guid SampleApplicationDocumentId,
    string SamplePhysicalBarcode);

/// <summary>
/// Seeds Narok County Government's ICT Industrial Attachment EDRMS structure,
/// following all TOR guidelines (arbitrary-depth hierarchy, compartmentalized attachee records,
/// DPA 2019 protections, KNADS retention rules, configurable workflows, and barcode custody).
/// </summary>
public static class NarokCountySeedData
{
    public static SeedContext Seed(
        IEdmsStore store,
        OrganizationService orgService,
        RegistryService registryService,
        RecordsService recordsService,
        WorkflowService workflowService,
        PhysicalFileService physicalService)
    {
        if (store.OrganizationUnits.Count > 0)
        {
            throw new InvalidOperationException("Store is already seeded.");
        }

        // 1. Security Classifications (DPA 2019 & ICTA.4.2.003:2023)
        store.Classifications.AddRange(new[]
        {
            new Classification { Code = "PUBLIC", Label = "Public Attachment Notice / Verified Certificate", SensitivityLevel = SensitivityLevel.Public, RequiresMfa = false, AllowMobileView = true, LawfulBasis = "Access to Information Act 2016" },
            new Classification { Code = "INTERNAL", Label = "ICT Attachment Administrative Record", SensitivityLevel = SensitivityLevel.Internal, RequiresMfa = false, AllowMobileView = true, LawfulBasis = "County ICT Training Operations" },
            new Classification { Code = "CONFIDENTIAL", Label = "Supervisor Evaluation & Placement Record", SensitivityLevel = SensitivityLevel.Confidential, RequiresMfa = true, AllowMobileView = false, LawfulBasis = "County ICT Governance & Academic Confidentiality" },
            new Classification { Code = "RESTRICTED", Label = "Director ICT Executive Clearance Record", SensitivityLevel = SensitivityLevel.Restricted, RequiresMfa = true, AllowMobileView = false, IsSealedByDefault = true, LawfulBasis = "Data Protection Act 2019" },
            new Classification { Code = "SEALED_HR", Label = "Sealed Attachee Personal / ID / Medical / Disciplinary Compartment", SensitivityLevel = SensitivityLevel.SealedHr, RequiresMfa = true, AllowMobileView = false, IsSealedByDefault = true, LawfulBasis = "Data Protection Act 2019 (Sensitive Personal Data)" }
        });

        // 2. ICT Attachment Retention Schedules (KNADS Cap 19 & DPA 2019 Minimization)
        var retApps = new RetentionRule { Code = "RET-ICT-ATT-01", Name = "ICT Attachment Applications & Unplaced Submissions", AuthorityReference = "KNADS Cap 19 / DPA 2019", TriggerEvent = "INTAKE_CLOSURE", ActiveYears = 1, SemiActiveYears = 2, FinalDisposition = DisposalAction.AuthorizedDestruction };
        var retDossier = new RetentionRule { Code = "RET-ICT-ATT-02", Name = "Placed Attachee Dossiers, Logbooks & University Assessments", AuthorityReference = "KNADS Cap 19 / NCG-ICT", TriggerEvent = "COMPLETION", ActiveYears = 2, SemiActiveYears = 5, FinalDisposition = DisposalAction.AuthorizedDestruction };
        var retCerts = new RetentionRule { Code = "RET-ICT-ATT-03", Name = "Signed Placement Letters & Completion Certificates Register", AuthorityReference = "KNADS Cap 19 Permanent Series", TriggerEvent = "DECLARATION", ActiveYears = 5, SemiActiveYears = 20, FinalDisposition = DisposalAction.ArchivalTransfer };
        store.RetentionRules.AddRange(new[] { retApps, retDossier, retCerts });

        // 3. ICT Attachment Staff Identities (Segregation of Duties — TOR Section 8)
        var sysAdmin = AddStaff(store, "NCG-ICT-001", "ict.sysadmin", "Eng. Kiprop Korir (ICT Platform Administrator)", "sysadmin@narok.go.ke", SystemRole.SystemPlatformAdmin);
        var recordsAdmin = AddStaff(store, "NCG-ICT-002", "ict.records", "Grace Naserian (ICT Records Administrator)", "ict.records@narok.go.ke", SystemRole.RecordsAdmin);
        var dirIct = AddStaff(store, "NCG-ICT-003", "director.ict", "Eng. Daniel Ole Kuyioni (Director of ICT & e-Government)", "director.ict@narok.go.ke", SystemRole.CountySecretary, SystemRole.ChiefOfficer);
        var ictSecretariat = AddStaff(store, "NCG-ICT-004", "ict.secretariat", "Faith Chepkemoi (Office of Director ICT Secretariat)", "secretariat.ict@narok.go.ke", SystemRole.SecretariatOfficer);
        var attCoordinator = AddStaff(store, "NCG-ICT-005", "ict.att.coordinator", "Mercy Naisiae (ICT Industrial Attachment Coordinator)", "attachments.ict@narok.go.ke", SystemRole.DepartmentalRecordsOwner, SystemRole.ChiefOfficer);
        var supDsu = AddStaff(store, "NCG-ICT-006", "sup.dsu", "Samuel Parsimei (Supervisor — Digital Systems Unit)", "dsu.supervisor@narok.go.ke", SystemRole.OfficerReviewer, SystemRole.DepartmentalRecordsOwner);
        var regOfficer = AddStaff(store, "NCG-ICT-007", "att.registry", "Peter Sankale (ICT Attachment Registry Officer)", "att.registry@narok.go.ke", SystemRole.RegistryOfficer);
        var confCustodian = AddStaff(store, "NCG-ICT-008", "att.confidential", "Beatrice Sironka (Attachee Confidential Records Custodian)", "att.custodian@narok.go.ke", SystemRole.HrPensionsOfficer, SystemRole.OfficerReviewer);
        var ordinaryHelpdesk = AddStaff(store, "NCG-ICT-009", "ict.helpdesk", "David Kipchumba (ICT Support & Helpdesk Officer)", "helpdesk@narok.go.ke", SystemRole.OfficerReviewer);
        var dpoAuditor = AddStaff(store, "NCG-ICT-010", "ict.dpo", "Adv. Esther Lemayian (Data Protection & Internal Audit)", "dpo@narok.go.ke", SystemRole.DataProtectionOfficer, SystemRole.InternalAuditor);

        // 4. Arbitrary-Depth Organization Tree scoped strictly to Narok County ICT & Attachment (6 levels deep!)
        var county = orgService.CreateUnit(null, OrgUnitType.County, "NCG", "Narok County Government", "Narok Town HQ", sysAdmin.Id);
        var ictDept = orgService.CreateUnit(county.Id, OrgUnitType.Department, "NCG-ICT", "Department of ICT & e-Government", "County HQ ICT Wing", sysAdmin.Id);
        var ictDir = orgService.CreateUnit(ictDept.Id, OrgUnitType.Directorate, "NCG-ICT-DIR", "Directorate of ICT Services & Innovation", "ICT Wing Floor 2", sysAdmin.Id);
        var dsuUnit = orgService.CreateUnit(ictDir.Id, OrgUnitType.Unit, "NCG-ICT-DSU", "Digital Systems Unit (Software & Web)", "ICT Lab 01", sysAdmin.Id);
        var infraUnit = orgService.CreateUnit(ictDir.Id, OrgUnitType.Unit, "NCG-ICT-INFRA", "ICT Infrastructure, Networks & Support Unit", "Server Room & NOC", sysAdmin.Id);
        _ = orgService.CreateUnit(ictDir.Id, OrgUnitType.Unit, "NCG-ICT-SEC", "Cybersecurity & Data Protection Unit", "ICT Wing Room 206", sysAdmin.Id);
        var attSection = orgService.CreateUnit(ictDir.Id, OrgUnitType.Section, "NCG-ICT-ATT", "ICT Industrial Attachment Coordination Section", "ICT Wing Room 104", sysAdmin.Id);
        var attRegUnit = orgService.CreateUnit(attSection.Id, OrgUnitType.RegistryUnit, "NCG-ICT-ATT-REG", "ICT Attachment Records & Confidential Registry", "ICT Registry Strongroom", sysAdmin.Id);

        // 5. Offices & Independent Positions (ORG-02)
        var offDir = AddOffice(store, ictDir.Id, "OFF-DIR-ICT", "Office of the Director of ICT", "ICT Wing Suite 201");
        var offAtt = AddOffice(store, attSection.Id, "OFF-ICT-ATT", "ICT Attachment Coordination Office", "ICT Wing Room 104");
        var offReg = AddOffice(store, attRegUnit.Id, "OFF-ATT-REG", "ICT Attachment Registry Office", "ICT Wing Ground Floor");
        var offDsu = AddOffice(store, dsuUnit.Id, "OFF-ICT-DSU", "Digital Systems Unit Office", "ICT Lab 01");
        var offInfra = AddOffice(store, infraUnit.Id, "OFF-ICT-INFRA", "ICT Infrastructure & Support Office", "NOC Wing");

        var posDirIct = AddPosition(store, offDir.Id, ictDir.Id, "POS-DIR-ICT", "Director of ICT & e-Government", null, true);
        var posIctSec = AddPosition(store, offDir.Id, ictDir.Id, "POS-ICT-SEC", "Office of Director ICT Secretariat", posDirIct.Id, false);
        var posCoord = AddPosition(store, offAtt.Id, attSection.Id, "POS-ICT-COORD", "ICT Industrial Attachment Coordinator", posDirIct.Id, true);
        var posSupDsu = AddPosition(store, offDsu.Id, dsuUnit.Id, "POS-SUP-DSU", "Unit Supervisor — Digital Systems Unit", posCoord.Id, false);
        var posSupInfra = AddPosition(store, offInfra.Id, infraUnit.Id, "POS-SUP-INFRA", "Unit Supervisor — ICT Infrastructure & Networks", posCoord.Id, false);
        var posAttReg = AddPosition(store, offReg.Id, attRegUnit.Id, "POS-ATT-REG", "ICT Attachment Registry Duty Officer", posCoord.Id, false);
        var posConfCust = AddPosition(store, offReg.Id, attRegUnit.Id, "POS-ATT-CONF", "Attachee Confidential Records Custodian", posCoord.Id, false);
        var posHelpdesk = AddPosition(store, offInfra.Id, infraUnit.Id, "POS-ICT-HELP", "ICT Support & Helpdesk Officer", posSupInfra.Id, false);

        // 6. Substantive Position Assignments
        AssignPosition(store, dirIct.Id, posDirIct.Id, ictDir.Id);
        AssignPosition(store, ictSecretariat.Id, posIctSec.Id, ictDir.Id);
        AssignPosition(store, attCoordinator.Id, posCoord.Id, attSection.Id);
        AssignPosition(store, supDsu.Id, posSupDsu.Id, dsuUnit.Id);
        AssignPosition(store, regOfficer.Id, posAttReg.Id, attRegUnit.Id);
        AssignPosition(store, confCustodian.Id, posConfCust.Id, attRegUnit.Id);
        AssignPosition(store, ordinaryHelpdesk.Id, posHelpdesk.Id, infraUnit.Id);

        // 7. ICT Attachment Registries (ORG-03)
        var intakeReg = new Registry
        {
            OrganizationUnitId = attRegUnit.Id,
            Code = "ICT-ATT",
            Name = "ICT Attachment Intake & Records Registry",
            RegistryType = RegistryType.Departmental,
            Location = "ICT Wing Ground Floor",
            DutyPositionIds = { posAttReg.Id }
        };
        var confReg = new Registry
        {
            OrganizationUnitId = attRegUnit.Id,
            Code = "ICT-CONF",
            Name = "ICT Attachment Confidential Dossier Registry",
            RegistryType = RegistryType.SpecialConfidential,
            Location = "ICT Registry Strongroom",
            DutyPositionIds = { posConfCust.Id }
        };
        store.Registries.AddRange(new[] { intakeReg, confReg });

        // 8. ICT Attachment Configurable Workflow Templates (TOR Section 7 & AT-15)
        workflowService.RegisterWorkflowDefinition(
            "WF-ICT-ATT-APP",
            "ICT Attachment Application & Placement (Registry -> Director ICT -> Coordinator -> Supervisor -> GovCA Sign -> Dispatch)",
            attSection.Id,
            WorkflowMode.Serial,
            new List<WorkflowStageDefinition>
            {
                new() { Order = 1, StageName = "Director ICT Intake & Slot Direction", TargetPositionCode = "POS-DIR-ICT", TargetWorkflowState = WorkflowState.Routed, SlaHours = 24, AllowSecretariatTriage = true },
                new() { Order = 2, StageName = "ICT Attachment Coordinator Verification & Unit Allocation", TargetPositionCode = "POS-ICT-COORD", TargetWorkflowState = WorkflowState.UnderReview, SlaHours = 48 },
                new() { Order = 3, StageName = "Director ICT Placement Approval & GovCA Signing", TargetPositionCode = "POS-DIR-ICT", TargetWorkflowState = WorkflowState.AwaitingSignature, SlaHours = 24, RequiresPkiSignature = true },
                new() { Order = 4, StageName = "ICT Attachment Registry Dispatch & Onboarding", TargetPositionCode = "POS-ATT-REG", TargetWorkflowState = WorkflowState.Dispatched, SlaHours = 12 }
            },
            recordsAdmin.Id);

        workflowService.RegisterWorkflowDefinition(
            "WF-ICT-ATT-LOGBOOK",
            "Attachee Weekly Logbook & University Assessment Review",
            dsuUnit.Id,
            WorkflowMode.Serial,
            new List<WorkflowStageDefinition>
            {
                new() { Order = 1, StageName = "Unit Supervisor Logbook Grading & Remarks", TargetPositionCode = "POS-SUP-DSU", TargetWorkflowState = WorkflowState.UnderReview, SlaHours = 24 },
                new() { Order = 2, StageName = "ICT Attachment Coordinator Endorsement", TargetPositionCode = "POS-ICT-COORD", TargetWorkflowState = WorkflowState.Approved, SlaHours = 24 }
            },
            recordsAdmin.Id);

        workflowService.RegisterWorkflowDefinition(
            "WF-ICT-ATT-CERT",
            "ICT Attachment Clearance & Completion Certificate Issuance",
            attSection.Id,
            WorkflowMode.Serial,
            new List<WorkflowStageDefinition>
            {
                new() { Order = 1, StageName = "Unit Supervisor Technical Clearance", TargetPositionCode = "POS-SUP-DSU", TargetWorkflowState = WorkflowState.Recommended, SlaHours = 24 },
                new() { Order = 2, StageName = "Coordinator Asset & Logbook Clearance", TargetPositionCode = "POS-ICT-COORD", TargetWorkflowState = WorkflowState.Approved, SlaHours = 24 },
                new() { Order = 3, StageName = "Director ICT Completion Certificate PKI Signing", TargetPositionCode = "POS-DIR-ICT", TargetWorkflowState = WorkflowState.AwaitingSignature, SlaHours = 24, RequiresPkiSignature = true },
                new() { Order = 4, StageName = "Registry Dispatch & Permanent Archival", TargetPositionCode = "POS-ATT-REG", TargetWorkflowState = WorkflowState.Dispatched, SlaHours = 12 }
            },
            recordsAdmin.Id);

        // 9. Pilot Sample Records strictly for ICT Attachment:
        // (a) Sealed Attachee Personal / ID / Insurance / Medical Compartment (DPA 2019 & AT-02)
        var attacheeDossier = recordsService.CreateOrGetStaffDossier(
            "ATT-2026-014", "Faith Naanyu (Maasai Mara University — BSc IT)", attRegUnit.Id, confReg.Id, confCustodian.Id, "REG-MMU-IT-2023-084");
        var sealedPersonal = recordsService.CreateSealedCompartment(attacheeDossier.Id, "PersonalMedicalId", confCustodian.Id);
        var (sealedDoc, _) = recordsService.UploadDocument(
            sealedPersonal.Id,
            "Confidential Attachee National ID, NITA Indemnity & Medical Emergency Form — ATT-2026-014",
            "ATTACHEE_CONFIDENTIAL_DOSSIER",
            "attachee-id-medical-att014.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("STRICTLY CONFIDENTIAL ICT ATTACHEE RECORD (DPA 2019): Faith Naanyu (ATT-2026-014), National ID 39482011, NITA Insurance Policy #NITA-2026-884, Emergency Medical Contact & Disciplinary Clearance."),
            confCustodian.Id,
            forceSealed: true);

        // (b) Incoming ICT Industrial Attachment Application routed through WF-ICT-ATT-APP
        var appIntake = registryService.RegisterIncoming(new IncomingCorrespondenceRequest(
            intakeReg.Id,
            attSection.Id,
            IntakeChannel.Email,
            "Registrar Academic Affairs — Maasai Mara University",
            "Director of ICT & e-Government, Narok County Government",
            "ICT Industrial Attachment Application — Brian Kiprotich (BSc Computer Science, May–Aug 2026 Intake)",
            "MMU/SCI/ATT/2026/042",
            SensitivityLevel.Internal,
            false,
            "NORMAL",
            "mmu-introduction-letter-brian-kiprotich.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Official University Introduction Letter from Maasai Mara University requesting 12-week ICT industrial attachment placement in Digital Systems Unit (software development and networking) for Brian Kiprotich (Reg: SB06/JP/MN/10421/2023)."),
            null,
            regOfficer.Id));

        workflowService.StartWorkflow("WF-ICT-ATT-APP", appIntake.CaseFile.Id, appIntake.Document.Id, regOfficer.Id, "NORMAL");

        // (c) Physical ICT Attachment File registered with Barcode (AT-07)
        var phy = physicalService.RegisterPhysicalAsset(
            attacheeDossier.Id,
            "PAPER-ICT-ATT-2026-014-VOL1",
            "County HQ ICT Wing",
            "ICT Registry Strongroom",
            "Cabinet A / Shelf 02",
            "Box ICT-ATT-2026-Q2",
            posConfCust.Id,
            confCustodian.Id);

        return new SeedContext(
            county.Id, ictDept.Id, ictDir.Id, dsuUnit.Id, infraUnit.Id, attSection.Id, attRegUnit.Id,
            intakeReg.Id, confReg.Id,
            posDirIct.Id, posIctSec.Id, posCoord.Id, posSupDsu.Id, posSupInfra.Id, posAttReg.Id, posConfCust.Id,
            dirIct.Id, ictSecretariat.Id, attCoordinator.Id, supDsu.Id, regOfficer.Id, confCustodian.Id,
            ordinaryHelpdesk.Id, sysAdmin.Id, recordsAdmin.Id, dpoAuditor.Id,
            sealedDoc.Id, appIntake.Document.Id, phy.Barcode);
    }

    private static StaffIdentity AddStaff(IEdmsStore store, string payroll, string username, string name, string email, params SystemRole[] roles)
    {
        var staff = new StaffIdentity
        {
            PayrollNumber = payroll,
            Username = username,
            FullName = name,
            Email = email,
            PkiCertificateSubjectDn = $"CN={name}, OU=Department of ICT and e-Government, O=Narok County Government, C=KE"
        };
        staff.Roles.AddRange(roles);
        store.StaffIdentities.Add(staff);
        return staff;
    }

    private static Office AddOffice(IEdmsStore store, Guid unitId, string code, string name, string loc)
    {
        var office = new Office { OrganizationUnitId = unitId, Code = code, Name = name, PhysicalLocation = loc };
        store.Offices.Add(office);
        return office;
    }

    private static Position AddPosition(IEdmsStore store, Guid officeId, Guid unitId, string code, string title, Guid? reportsTo, bool canPkiSign)
    {
        var pos = new Position
        {
            OfficeId = officeId,
            OrganizationUnitId = unitId,
            Code = code,
            Title = title,
            ReportingToPositionId = reportsTo,
            CanSignAdvancedPki = canPkiSign
        };
        store.Positions.Add(pos);
        return pos;
    }

    private static void AssignPosition(IEdmsStore store, Guid staffId, Guid posId, Guid unitId, string type = "SUBSTANTIVE")
    {
        store.PositionAssignments.Add(new PositionAssignment
        {
            StaffId = staffId,
            PositionId = posId,
            OrganizationUnitId = unitId,
            AssignmentType = type
        });
    }
}
