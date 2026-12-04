/* ============================================================================
   Narok County Government — ICT Industrial Attachment EDRMS
   SharePoint Records Center — Tabbed Command Ribbon Client
   ============================================================================ */

const STORAGE_KEY = "narok_ict_attachment_edrms_v1";
const SESSION_KEY = "narok_ict_att_session_v1";
const ACCOUNTS_KEY = "narok_ict_att_accounts_v1";

// Enforce Login Page redirect if no active officer session
const activeSessionRaw = sessionStorage.getItem(SESSION_KEY) || localStorage.getItem(SESSION_KEY);
if (!activeSessionRaw) {
  window.location.replace("login.html");
}
const activeSession = activeSessionRaw ? JSON.parse(activeSessionRaw) : null;

const SYNONYMS = {
  attachment: ["attachee", "internship", "kiambatisho", "placement", "mafunzo"],
  kiambatisho: ["attachment", "attachee", "placement", "mafunzo"],
  student: ["mwanafunzi", "attachee", "university", "college"],
  mwanafunzi: ["student", "attachee", "university"],
  certificate: ["cheti", "completion", "clearance"],
  cheti: ["certificate", "completion", "clearance"],
  logbook: ["assessment", "evaluation", "kitabu"],
  letter: ["barua", "introduction", "placement"],
  barua: ["letter", "introduction", "placement"],
  nita: ["insurance", "indemnity", "medical", "confidential"]
};

const state = {
  db: null,
  selectedDocId: null,
  openModalDocId: null,
  quickFilter: ""
};

function defaultDatabase() {
  return {
    units: [
      { id: "u-ncg", parentId: null, depth: 1, code: "NCG", name: "Narok County Government", unitType: "County", officeLocation: "Narok Town HQ", status: "Active" },
      { id: "u-ict", parentId: "u-ncg", depth: 2, code: "NCG-ICT", name: "Department of ICT & e-Government", unitType: "Department", officeLocation: "County HQ ICT Wing", status: "Active" },
      { id: "u-dir", parentId: "u-ict", depth: 3, code: "NCG-ICT-DIR", name: "Directorate of ICT Services & Innovation", unitType: "Directorate", officeLocation: "ICT Wing Floor 2", status: "Active" },
      { id: "u-dsu", parentId: "u-dir", depth: 4, code: "NCG-ICT-DSU", name: "Digital Systems Unit (Software & Web)", unitType: "Unit", officeLocation: "ICT Lab 01", status: "Active" },
      { id: "u-infra", parentId: "u-dir", depth: 4, code: "NCG-ICT-INFRA", name: "ICT Infrastructure, Networks & Support Unit", unitType: "Unit", officeLocation: "Server Room & NOC", status: "Active" },
      { id: "u-sec", parentId: "u-dir", depth: 4, code: "NCG-ICT-SEC", name: "Cybersecurity & Data Protection Unit", unitType: "Unit", officeLocation: "ICT Wing Room 206", status: "Active" },
      { id: "u-att", parentId: "u-dir", depth: 4, code: "NCG-ICT-ATT", name: "ICT Industrial Attachment Coordination Section", unitType: "Section", officeLocation: "ICT Wing Room 104", status: "Active" },
      { id: "u-attreg", parentId: "u-att", depth: 5, code: "NCG-ICT-ATT-REG", name: "ICT Attachment Records & Confidential Registry", unitType: "RegistryUnit", officeLocation: "ICT Registry Strongroom", status: "Active" },
      { id: "u-attdesk", parentId: "u-attreg", depth: 6, code: "NCG-ICT-ATT-DESK", name: "ICT Attachee Intake & Logbook Desk", unitType: "Desk", officeLocation: "ICT Wing Room 105", status: "Active" }
    ],
    staff: [
      { id: "s-dir", fullName: "Eng. Daniel Ole Kuyioni — Director of ICT", roles: ["CountySecretary", "ChiefOfficer"], unitId: "u-dir", posCode: "POS-DIR-ICT", canSignPki: true },
      { id: "s-sec", fullName: "Faith Chepkemoi — Director ICT Secretariat", roles: ["SecretariatOfficer"], unitId: "u-dir", posCode: "POS-ICT-SEC", canSignPki: false },
      { id: "s-coord", fullName: "Mercy Naisiae — ICT Attachment Coordinator", roles: ["DepartmentalRecordsOwner"], unitId: "u-att", posCode: "POS-ICT-COORD", canSignPki: true },
      { id: "s-dsu", fullName: "Samuel Parsimei — Digital Systems Supervisor", roles: ["OfficerReviewer"], unitId: "u-dsu", posCode: "POS-SUP-DSU", canSignPki: false },
      { id: "s-conf", fullName: "Beatrice Sironka — Attachee Confidential Custodian", roles: ["HrPensionsOfficer"], unitId: "u-attreg", posCode: "POS-ATT-CONF", canSignPki: false },
      { id: "s-reg", fullName: "Peter Sankale — ICT Attachment Registry Officer", roles: ["RegistryOfficer"], unitId: "u-attreg", posCode: "POS-ATT-REG", canSignPki: false },
      { id: "s-help", fullName: "David Kipchumba — ICT Helpdesk Officer", roles: ["OfficerReviewer"], unitId: "u-infra", posCode: "POS-ICT-HELP", canSignPki: false },
      { id: "s-admin", fullName: "Eng. Kiprop Korir — ICT Platform Admin", roles: ["SystemPlatformAdmin"], unitId: "u-ict", posCode: "POS-ICT-ADMIN", canSignPki: false }
    ],
    registries: [
      { id: "r-att", code: "ICT-ATT", name: "ICT Attachment Intake & Records Registry" },
      { id: "r-conf", code: "ICT-CONF", name: "ICT Attachment Confidential Dossier Registry" }
    ],
    documents: [
      {
        documentId: "doc-att-01",
        documentReference: "NCG/ICT-ATT/2026/00001/DOC-01",
        title: "ICT Industrial Attachment Application — Brian Kiprotich (Maasai Mara University, BSc CS)",
        sensitivity: "Internal",
        isSealed: false,
        owningUnitId: "u-att",
        lifecycleState: "FullySigned",
        isDeclaredRecord: false,
        content: "Official University Introduction Letter from Maasai Mara University requesting 12-week ICT industrial attachment placement in Digital Systems Unit (May–Aug 2026 intake). Reg No: SB06/JP/MN/10421/2023."
      },
      {
        documentId: "doc-att-02",
        documentReference: "NCG/ICT-ATT/2026/00002/DOC-01",
        title: "Weekly ICT Attachment Logbook & Assessment — Kelvin Sironka (Networking & NOC)",
        sensitivity: "Confidential",
        isSealed: false,
        owningUnitId: "u-infra",
        lifecycleState: "UnderReview",
        isDeclaredRecord: false,
        content: "Weeks 1–6 industrial attachment technical logbook covering LAN cabling, VLAN switch configuration, and county helpdesk support for supervisor grading."
      },
      {
        documentId: "doc-att-sealed",
        documentReference: "NCG/ICT/ATT/ATT-2026-014/CONFIDENTIAL/D001",
        title: "Confidential Attachee National ID, NITA Indemnity & Medical Form — ATT-2026-014",
        sensitivity: "SealedHr",
        isSealed: true,
        owningUnitId: "u-attreg",
        lifecycleState: "DeclaredRecord",
        isDeclaredRecord: true,
        content: "STRICTLY CONFIDENTIAL ICT ATTACHEE RECORD (DPA 2019): Faith Naanyu (ATT-2026-014), National ID 39482011, NITA Insurance Policy #NITA-2026-884 & emergency medical clearance."
      }
    ],
    workflowDefs: [
      {
        code: "WF-ICT-ATT-APP", version: 1, name: "ICT Attachment Application & Placement",
        stages: [
          { order: 1, stageName: "Director ICT Intake & Slot Direction", targetPositionCode: "POS-DIR-ICT", allowSecretariat: true },
          { order: 2, stageName: "ICT Attachment Coordinator Allocation", targetPositionCode: "POS-ICT-COORD", allowSecretariat: false },
          { order: 3, stageName: "Director ICT Approval & GovCA Signing", targetPositionCode: "POS-DIR-ICT", allowSecretariat: false },
          { order: 4, stageName: "ICT Attachment Registry Dispatch", targetPositionCode: "POS-ATT-REG", allowSecretariat: false }
        ]
      },
      {
        code: "WF-ICT-ATT-LOGBOOK", version: 1, name: "Attachee Weekly Logbook & University Assessment Review",
        stages: [
          { order: 1, stageName: "Unit Supervisor Logbook Grading", targetPositionCode: "POS-SUP-DSU", allowSecretariat: false },
          { order: 2, stageName: "ICT Attachment Coordinator Endorsement", targetPositionCode: "POS-ICT-COORD", allowSecretariat: false }
        ]
      },
      {
        code: "WF-ICT-ATT-CERT", version: 1, name: "ICT Attachment Clearance & Completion Certificate",
        stages: [
          { order: 1, stageName: "Unit Supervisor Technical Clearance", targetPositionCode: "POS-SUP-DSU", allowSecretariat: false },
          { order: 2, stageName: "Coordinator Asset & Logbook Clearance", targetPositionCode: "POS-ICT-COORD", allowSecretariat: false },
          { order: 3, stageName: "Director ICT Completion Certificate Signing", targetPositionCode: "POS-DIR-ICT", allowSecretariat: false },
          { order: 4, stageName: "Registry Dispatch & Permanent Archival", targetPositionCode: "POS-ATT-REG", allowSecretariat: false }
        ]
      }
    ],
    tasks: [
      {
        id: "tsk-att-1", workflowCode: "WF-ICT-ATT-APP", stageIndex: 0, documentId: "doc-att-01",
        stageName: "Director ICT Intake & Slot Direction", targetPosCode: "POS-DIR-ICT", allowSecretariat: true,
        status: "Pending", instructions: "NCG/ICT-ATT/2026/00001 — Maasai Mara University attachment application (Brian Kiprotich, BSc CS).",
        sentAt: new Date(Date.now() - 3600 * 1000 * 2).toISOString()
      },
      {
        id: "tsk-att-2", workflowCode: "WF-ICT-ATT-LOGBOOK", stageIndex: 0, documentId: "doc-att-02",
        stageName: "Unit Supervisor Logbook Grading", targetPosCode: "POS-SUP-DSU", allowSecretariat: false,
        status: "InProgress", instructions: "NCG/ICT-ATT/2026/00002 — Weekly ICT attachment logbook ready for supervisor review.",
        sentAt: new Date(Date.now() - 3600 * 1000 * 5).toISOString()
      }
    ],
    physicalAssets: [
      {
        barcode: "PHY-NCG-ICT-2026-000001", paperReference: "PAPER-ICT-ATT-2026-014-VOL1",
        building: "County HQ ICT Wing", room: "ICT Registry Strongroom", shelf: "Cabinet A / Shelf 02 / Box Q2",
        digitizationStatus: "LINKED (300 PPI)", status: "InRegistry"
      },
      {
        barcode: "PHY-NCG-ICT-2026-000002", paperReference: "LOGBOOK-MMU-BRIAN-2026",
        building: "County HQ ICT Wing", room: "ICT Lab 01 (DSU)", shelf: "Supervisor Rack B-01 / Box LOG-2026",
        digitizationStatus: "QC_PASSED (99.4%)", status: "OnLoan"
      }
    ],
    signatures: [
      {
        documentId: "doc-att-01", documentReference: "NCG/ICT-ATT/2026/00001/DOC-01",
        signerRoleTitle: "Director of ICT & e-Government — Narok County Government",
        publicVerificationCode: "NCG-VERIFY-ICTATT01",
        certificateIssuer: "Government Certification Authority (GovCA / NPKI Kenya)",
        certificateSerial: "GOVCA-KE-2026-ICT003-9C4E12",
        documentSha256: "7f83b1657ff1fc53b92dc18148a1d65dfc2d4b1fa3d677284addd200126d9069",
        trustedTimestamp: new Date(Date.now() - 1800 * 1000).toISOString()
      }
    ],
    auditEvents: []
  };
}

async function sha256Hex(input) {
  if (window.crypto?.subtle) {
    const buf = await window.crypto.subtle.digest("SHA-256", new TextEncoder().encode(input));
    return [...new Uint8Array(buf)].map(b => b.toString(16).padStart(2, "0")).join("");
  }
  let h1 = 0x811c9dc5, h2 = 0x01000193;
  for (let i = 0; i < input.length; i++) {
    h1 = Math.imul(h1 ^ input.charCodeAt(i), 0x01000193);
    h2 = Math.imul(h2 ^ (input.charCodeAt(i) + i), 0x85ebca6b);
  }
  return ((h1 >>> 0).toString(16).padStart(8, "0") + (h2 >>> 0).toString(16).padStart(8, "0")).repeat(4);
}

function saveDb() {
  try { localStorage.setItem(STORAGE_KEY, JSON.stringify(state.db)); } catch { /* ignore */ }
}

async function appendAudit(action, resourceType, result, reason) {
  const events = state.db.auditEvents;
  const prevHash = events.length ? events[events.length - 1].eventHash : "0".repeat(64);
  const seq = events.length + 1;
  const eventHash = await sha256Hex(`${seq}|${action}|${resourceType}|${result}|${reason}|${prevHash}`);
  events.push({ sequenceNumber: seq, action, resourceType, result, reason, prevHash, eventHash });
  saveDb();
}

async function verifyAuditChain() {
  let expectedPrev = "0".repeat(64);
  for (const ev of state.db.auditEvents) {
    if (ev.prevHash !== expectedPrev) return { isIntact: false, message: `Tampering detected at sequence #${ev.sequenceNumber}.` };
    const recomputed = await sha256Hex(`${ev.sequenceNumber}|${ev.action}|${ev.resourceType}|${ev.result}|${ev.reason}|${ev.prevHash}`);
    if (recomputed !== ev.eventHash) return { isIntact: false, message: `Hash mismatch at sequence #${ev.sequenceNumber}.` };
    expectedPrev = ev.eventHash;
  }
  return { isIntact: true, message: `SHA-256 hash chain verified intact across ${state.db.auditEvents.length} append-only audit records.` };
}

function showToast(msg, isError = false) {
  const el = document.getElementById("toastBar");
  el.textContent = msg;
  el.classList.remove("hidden", "error");
  if (isError) el.classList.add("error");
  clearTimeout(el._timer);
  el._timer = setTimeout(() => el.classList.add("hidden"), 4200);
}

const currentStaffId = () => document.getElementById("actorSelect").value;
const currentActor = () => state.db.staff.find(s => s.id === currentStaffId());
const isMfa = () => document.getElementById("mfaToggle").checked;

function canAccessDocument(doc, actor, mfa) {
  if (!actor) return { allowed: false, reason: "No active officer session." };
  if (doc.isSealed || doc.sensitivity === "SealedHr") {
    if (!mfa) return { allowed: false, reason: "DENY: MFA verification required for sealed attachee records." };
    if (actor.roles.includes("SystemPlatformAdmin")) {
      return { allowed: false, reason: "DENY: ICT Administrators lack automatic entitlement to sealed student dossiers (Section 4 & 8)." };
    }
    if (!actor.roles.includes("HrPensionsOfficer")) {
      return { allowed: false, reason: "DENY: Sealed student National ID / Medical / NITA record restricted to Confidential Custodian (DPA 2019)." };
    }
    return { allowed: true, reason: "ALLOW: Authorized Attachee Confidential Custodian with MFA." };
  }
  if ((doc.sensitivity === "Confidential" || doc.sensitivity === "Restricted") && !mfa) {
    return { allowed: false, reason: "DENY: MFA verification required for Confidential/Restricted records." };
  }
  return { allowed: true, reason: "ALLOW: Authorized ICT officer." };
}

function switchView(viewKey) {
  document.querySelectorAll(".nav-btn").forEach(b => b.classList.toggle("active", b.dataset.view === viewKey));
  document.querySelectorAll(".view").forEach(v => v.classList.toggle("active", v.id === `view-${viewKey}`));
  closeSidebar();
}

function activateSubtab(groupName, tabId) {
  const bar = document.querySelector(`.subtab-bar[data-tab-group="${groupName}"]`);
  if (!bar) return;
  bar.querySelectorAll(".subtab").forEach(btn => btn.classList.toggle("active", btn.dataset.tab === tabId));
  bar.closest(".view").querySelectorAll(".tab-pane").forEach(pane => pane.classList.toggle("active", pane.id === `pane-${tabId}`));
}

async function init() {
  const saved = localStorage.getItem(STORAGE_KEY);
  if (saved) {
    try { state.db = JSON.parse(saved); } catch { state.db = null; }
  }
  if (!state.db) {
    state.db = defaultDatabase();
    await appendAudit("ORG_UNIT_CREATE", "OrganizationUnit", "Success", "Initialized 6-level Narok County ICT Attachment hierarchy");
    await appendAudit("SEALED_COMPARTMENT_CREATED", "CaseFile", "Success", "Created DPA 2019 sealed compartment ATT-2026-014");
    await appendAudit("CORRESPONDENCE_REGISTERED", "Document", "Success", "Registered Maasai Mara University application NCG/ICT-ATT/2026/00001");
    await appendAudit("DOCUMENT_PKI_SIGNED", "Signature", "Success", "Director of ICT signed Placement Letter via GovCA (NCG-VERIFY-ICTATT01)");
  }

  // Merge newly registered ICT accounts from login.html
  try {
    const customAccounts = JSON.parse(localStorage.getItem(ACCOUNTS_KEY) || "[]");
    for (const acc of customAccounts) {
      if (!state.db.staff.some(s => s.id === acc.id)) {
        const pNo = acc.personalNumber ? ` [${acc.personalNumber}]` : "";
        state.db.staff.push({
          id: acc.id,
          fullName: acc.role === "SystemPlatformAdmin"
            ? `${acc.fullName}${pNo} — ICT Administrator`
            : `${acc.fullName}${pNo} (ICT)`,
          roles: [acc.role || "OfficerReviewer"],
          unitId: acc.role === "SystemPlatformAdmin" ? "u-ict" : "u-att",
          posCode: acc.role === "SystemPlatformAdmin" ? "POS-ICT-ADMIN"
            : acc.role === "CountySecretary" ? "POS-DIR-ICT"
              : acc.role === "DepartmentalRecordsOwner" ? "POS-ICT-COORD"
                : acc.role === "RegistryOfficer" ? "POS-ATT-REG"
                  : "POS-SUP-DSU",
          canSignPki: acc.role === "CountySecretary" || acc.role === "DepartmentalRecordsOwner"
        });
      }
    }
  } catch { /* ignore */ }

  document.getElementById("actorSelect").innerHTML = state.db.staff
    .map(s => `<option value="${s.id}">${s.fullName}</option>`)
    .join("");

  if (activeSession) {
    const select = document.getElementById("actorSelect");
    if (state.db.staff.some(s => s.id === activeSession.staffId)) {
      select.value = activeSession.staffId;
    }
    document.getElementById("mfaToggle").checked = Boolean(activeSession.mfaVerified);
    if (!activeSession.audited) {
      activeSession.audited = true;
      sessionStorage.setItem(SESSION_KEY, JSON.stringify(activeSession));
      await appendAudit("OFFICER_LOGIN", "Session", "Success", `${currentActor()?.fullName || activeSession.fullName} signed in via OTP`);
    }
  }

  state.selectedDocId = state.db.documents[0]?.documentId || null;
  populateSelectors();
  await renderAll();
}

function populateSelectors() {
  document.getElementById("regSelect").innerHTML = state.db.registries
    .map(r => `<option value="${r.id}">${r.name} (${r.code})</option>`)
    .join("");

  const unitOpts = state.db.units
    .map(u => `<option value="${u.id}">${u.name} (${u.code})</option>`)
    .join("");
  document.getElementById("unitSelect").innerHTML = unitOpts;
  document.getElementById("parentUnitSelect").innerHTML = unitOpts;

  document.getElementById("signDocSelect").innerHTML = state.db.documents
    .map(d => `<option value="${d.documentId}">${d.documentReference} — ${d.title}</option>`)
    .join("");
}

window.selectDocRow = (docId) => {
  state.selectedDocId = docId;
  renderAll();
};

async function renderAll() {
  const db = state.db;
  const actor = currentActor();
  const mfa = isMfa();
  const q = state.quickFilter.trim().toLowerCase();

  const matchesFilter = (str) => !q || str.toLowerCase().includes(q);
  const filteredDocs = db.documents.filter(d => {
    const access = canAccessDocument(d, actor, mfa);
    const title = access.allowed ? d.title : `[SEALED STUB ${d.documentReference}]`;
    return matchesFilter(`${d.documentReference} ${title} ${d.sensitivity} ${d.lifecycleState}`);
  });

  const declaredDocs = filteredDocs.filter(d => d.isDeclaredRecord);
  const sealedDocs = filteredDocs.filter(d => d.isSealed || d.sensitivity === "SealedHr");
  const placementUnits = db.units.filter(u => ["Unit", "Section"].includes(u.unitType));

  // Sub-tab Counters
  document.getElementById("cntAllDocs").textContent = db.documents.length;
  document.getElementById("cntDeclared").textContent = db.documents.filter(d => d.isDeclaredRecord).length;
  document.getElementById("cntSealed").textContent = db.documents.filter(d => d.isSealed || d.sensitivity === "SealedHr").length;
  document.getElementById("cntUnits").textContent = placementUnits.length;
  document.getElementById("cntPhy").textContent = db.physicalAssets.length;
  document.getElementById("cntSigs").textContent = db.signatures.length;
  document.getElementById("cntAudit").textContent = db.auditEvents.length;

  // All Attachment Records Grid
  document.getElementById("recordsRegisterBody").innerHTML = filteredDocs.length
    ? filteredDocs.map(doc => {
        const unit = db.units.find(u => u.id === doc.owningUnitId);
        const access = canAccessDocument(doc, actor, mfa);
        const title = access.allowed ? doc.title : `[SEALED RECORD — SAFE STUB ${doc.documentReference}]`;
        return `<tr>
          <td><code>${doc.documentReference}</code></td>
          <td><strong>${title}</strong></td>
          <td>${unit ? unit.code : "-"}</td>
          <td><span class="label ${doc.isSealed ? "label-red" : doc.sensitivity === "Confidential" ? "label-gold" : "label-green"}">${doc.sensitivity}</span></td>
          <td><span class="label ${doc.isDeclaredRecord ? "label-black" : "label-neutral"}">${doc.lifecycleState}</span></td>
          <td class="col-act">
            <button type="button" class="btn btn-sm btn-green" onclick="openDocument('${doc.documentId}')">Open</button>
          </td>
        </tr>`;
      }).join("")
    : `<tr><td colspan="6" class="empty-cell">No matching records.</td></tr>`;

  // Declared Masters Tab
  document.getElementById("declaredRecordsBody").innerHTML = declaredDocs.length
    ? declaredDocs.map(doc => {
        const unit = db.units.find(u => u.id === doc.owningUnitId);
        const access = canAccessDocument(doc, actor, mfa);
        const title = access.allowed ? doc.title : `[SEALED RECORD — SAFE STUB ${doc.documentReference}]`;
        return `<tr>
          <td><code>${doc.documentReference}</code></td>
          <td><strong>${title}</strong></td>
          <td>${unit ? unit.code : "-"}</td>
          <td><span class="label ${doc.isSealed ? "label-red" : "label-green"}">${doc.sensitivity}</span></td>
          <td><span class="label label-black">Immutable Master</span></td>
          <td class="col-act"><button type="button" class="btn btn-sm btn-green" onclick="openDocument('${doc.documentId}')">Open</button></td>
        </tr>`;
      }).join("")
    : `<tr><td colspan="6" class="empty-cell">No declared official records yet. Open any document and click "Declare".</td></tr>`;

  // Sealed DPA 2019 Tab
  document.getElementById("sealedRecordsBody").innerHTML = sealedDocs.length
    ? sealedDocs.map(doc => {
        const access = canAccessDocument(doc, actor, mfa);
        const title = access.allowed ? doc.title : `[SEALED DPA 2019 — SAFE STUB ${doc.documentReference}]`;
        return `<tr>
          <td><code>${doc.documentReference}</code></td>
          <td><strong>${title}</strong></td>
          <td><span class="label ${access.allowed ? "label-green" : "label-red"}">${access.allowed ? "Authorized" : "Restricted"}</span></td>
          <td>${doc.lifecycleState}</td>
          <td class="col-act"><button type="button" class="btn btn-sm btn-green" onclick="openDocument('${doc.documentId}')">Open</button></td>
        </tr>`;
      }).join("")
    : `<tr><td colspan="5" class="empty-cell">No sealed records found.</td></tr>`;

  // ICT Placement Units Tab
  const onLoanCount = db.physicalAssets.filter(p => p.status === "OnLoan").length;
  document.getElementById("deptMetricsBody").innerHTML = placementUnits.map(u => {
    const docsInUnit = db.documents.filter(d => d.owningUnitId === u.id);
    const unitDocIds = new Set(docsInUnit.map(d => d.documentId));
    const unitTasks = db.tasks.filter(t => t.status !== "Completed" && unitDocIds.has(t.documentId)).length;
    return `<tr>
      <td><code>${u.code}</code></td>
      <td><strong>${u.name}</strong></td>
      <td>${unitTasks}</td>
      <td><span class="label label-green">0</span></td>
      <td>${docsInUnit.filter(d => d.isDeclaredRecord).length}</td>
      <td>${u.code === "NCG-ICT-DSU" ? onLoanCount : 0}</td>
    </tr>`;
  }).join("");

  // Workflow Inbox Tabs
  const isSecretariat = actor?.roles?.includes("SecretariatOfficer");
  const activeAllTasks = db.tasks.filter(t => t.status !== "Completed");
  const myTasks = activeAllTasks.filter(t => t.targetPosCode === actor?.posCode || (t.allowSecretariat && isSecretariat));
  document.getElementById("cntMyTasks").textContent = myTasks.length;
  document.getElementById("cntAllTasks").textContent = activeAllTasks.length;

  document.getElementById("inboxTableBody").innerHTML = myTasks.length
    ? myTasks.map(t => `<tr>
        <td><code>${t.workflowCode}</code></td>
        <td><strong>${t.stageName}</strong></td>
        <td><code>${t.targetPosCode}</code></td>
        <td>${t.instructions}</td>
        <td><span class="label label-gold">${t.status}</span></td>
        <td>${new Date(t.sentAt).toLocaleString()}</td>
        <td>
          <div class="action-group">
            ${isSecretariat
        ? `<button type="button" class="btn btn-sm btn-green" onclick="actOnTask('${t.id}','Triage')">Triage</button>`
        : `<button type="button" class="btn btn-sm btn-green" onclick="actOnTask('${t.id}','Advance')">Approve</button>
                 <button type="button" class="btn btn-sm btn-red" onclick="actOnTask('${t.id}','Return')">Return</button>`}
          </div>
        </td>
      </tr>`).join("")
    : `<tr><td colspan="7" class="empty-cell">No pending tasks in <strong>${actor?.fullName}</strong>'s position queue.</td></tr>`;

  document.getElementById("allTasksTableBody").innerHTML = activeAllTasks.length
    ? activeAllTasks.map(t => `<tr>
        <td><code>${t.workflowCode}</code></td>
        <td><strong>${t.stageName}</strong></td>
        <td><code>${t.targetPosCode}</code></td>
        <td>${t.instructions}</td>
        <td><span class="label label-gold">${t.status}</span></td>
        <td>${new Date(t.sentAt).toLocaleString()}</td>
      </tr>`).join("")
    : `<tr><td colspan="6" class="empty-cell">All county attachment tasks are completed.</td></tr>`;

  document.getElementById("workflowDefsBody").innerHTML = db.workflowDefs
    .map(w => `<tr>
      <td><code>${w.code} v${w.version}</code></td>
      <td><strong>${w.name}</strong></td>
      <td>${w.stages.map(s => `${s.order}. ${s.stageName} [${s.targetPositionCode}]`).join(" &rarr; ")}</td>
    </tr>`).join("");

  // Physical Custody Table
  document.getElementById("physicalBody").innerHTML = db.physicalAssets
    .filter(p => matchesFilter(`${p.barcode} ${p.paperReference} ${p.shelf} ${p.status}`))
    .map(p => `<tr>
      <td><code>${p.barcode}</code></td>
      <td><strong>${p.paperReference}</strong></td>
      <td>${p.building} / ${p.room} / ${p.shelf}</td>
      <td>${p.digitizationStatus}</td>
      <td><span class="label ${p.status === "OnLoan" ? "label-gold" : "label-green"}">${p.status}</span></td>
      <td><button type="button" class="btn btn-sm ${p.status === "InRegistry" ? "btn-green" : "btn-red"}" onclick="togglePhysical('${p.barcode}')">${p.status === "InRegistry" ? "Checkout" : "Return"
      }</button></td>
    </tr>`).join("");

  // Signatures Ledger
  document.getElementById("signaturesTableBody").innerHTML = db.signatures.length
    ? db.signatures.map(s => `<tr>
        <td><span class="label label-green">${s.publicVerificationCode}</span></td>
        <td><code>${s.documentReference}</code></td>
        <td><strong>${s.signerRoleTitle}</strong></td>
        <td><code>${s.certificateSerial}</code></td>
        <td><code>${s.documentSha256.slice(0, 24)}...</code></td>
      </tr>`).join("")
    : `<tr><td colspan="5" class="empty-cell">No GovCA signed documents recorded yet.</td></tr>`;

  // Org Units Grid (Flush-left straight vertical alignment)
  document.getElementById("orgTreeBody").innerHTML = db.units
    .map(u => `<tr>
      <td><span class="label label-gold">L${u.depth}</span></td>
      <td><code>${u.code}</code></td>
      <td><strong>${u.name}</strong></td>
      <td>${u.unitType}</td>
      <td>${u.officeLocation}</td>
      <td><span class="label label-green">${u.status}</span></td>
    </tr>`).join("");

  // Audit Ledger Tabs
  const chain = await verifyAuditChain();
  document.getElementById("auditChainBanner").textContent = chain.message;
  const revAudit = [...db.auditEvents].reverse();
  const auditRow = e => `<tr>
    <td><strong>#${e.sequenceNumber}</strong></td>
    <td><code>${e.action}</code></td>
    <td>${e.resourceType}</td>
    <td><span class="label ${e.result === "Deny" || e.result === "Quarantined" ? "label-red" : "label-green"}">${e.result}</span></td>
    <td>${e.reason}</td>
    <td><code>${e.eventHash.slice(0, 18)}...</code></td>
  </tr>`;

  document.getElementById("auditBody").innerHTML = revAudit.map(auditRow).join("");
  const secEvents = revAudit.filter(e => e.result === "Deny" || e.result === "Quarantined");
  document.getElementById("auditSecBody").innerHTML = secEvents.length
    ? secEvents.map(auditRow).join("")
    : `<tr><td colspan="6" class="empty-cell">No access denials or quarantined uploads recorded.</td></tr>`;

  // Live Government Statistical Analytics Tab Rendering
  const totalDocs = db.documents.length;
  const declaredDocsTotal = db.documents.filter(d => d.isDeclaredRecord).length;
  const signedDocsTotal = db.documents.filter(d => d.lifecycleState === "FullySigned").length;
  const totalPhy = db.physicalAssets.length;
  const signedPct = totalDocs ? Math.round((signedDocsTotal / totalDocs) * 100) : 0;
  const declaredPct = totalDocs ? Math.round((declaredDocsTotal / totalDocs) * 100) : 0;
  const loanPct = totalPhy ? Math.round((onLoanCount / totalPhy) * 100) : 0;

  document.getElementById("analyticsSummaryBar").innerHTML = `
    <tr>
      <td>${totalDocs}<small>ICT Attachment Files</small></td>
      <td>${signedPct}%<small>${db.signatures.length} GovCA Certificate(s)</small></td>
      <td>${declaredPct}%<small>${declaredDocsTotal} Immutable Master(s)</small></td>
      <td>${activeAllTasks.length}<small>Pending Position Tasks</small></td>
      <td>${loanPct}%<small>${onLoanCount} of ${totalPhy} Physical Folders</small></td>
    </tr>
  `;

    const renderStatTable = (containerId, categoryHeading, rows) => {
      const total = Math.max(1, rows.reduce((sum, r) => sum + r.value, 0));
      const maxVal = Math.max(1, ...rows.map(r => r.value));
      document.getElementById(containerId).innerHTML = `
      <table class="gov-register-table">
        <thead>
          <tr>
            <th>${categoryHeading}</th>
            <th>Count</th>
            <th>Share</th>
            <th class="stat-bar-cell">Distribution</th>
          </tr>
        </thead>
        <tbody>
          ${rows.map(r => {
        const sharePct = Math.round((r.value / total) * 100);
        const barPct = Math.round((r.value / maxVal) * 100);
        return `<tr>
              <td>${r.label}</td>
              <td><strong>${r.value}</strong></td>
              <td>${sharePct}%</td>
              <td class="stat-bar-cell">
                <div class="stat-bar-track"><div class="stat-bar-fill ${r.cls || ""}" style="width:${barPct}%"></div></div>
              </td>
            </tr>`;
      }).join("")}
        </tbody>
      </table>
    `;
    };

      renderStatTable("chartClassification", "Classification Tier", [
        { label: "Internal (Applications & Letters)", value: db.documents.filter(d => d.sensitivity === "Internal").length, cls: "" },
        { label: "Confidential (Logbooks & Assessments)", value: db.documents.filter(d => d.sensitivity === "Confidential").length, cls: "fill-navy" },
        { label: "Restricted (Executive Clearance)", value: db.documents.filter(d => d.sensitivity === "Restricted").length, cls: "fill-gold" },
        { label: "Sealed DPA 2019 (ID / Medical / NITA)", value: db.documents.filter(d => d.isSealed || d.sensitivity === "SealedHr").length, cls: "fill-red" },
        { label: "Public (Verified Notices)", value: db.documents.filter(d => d.sensitivity === "Public").length, cls: "" }
      ]);

      renderStatTable("chartLifecycle", "Lifecycle Stage", [
        { label: "Draft / Intake", value: db.documents.filter(d => d.lifecycleState === "Draft").length, cls: "fill-navy" },
        { label: "Under Review", value: db.documents.filter(d => d.lifecycleState === "UnderReview").length, cls: "fill-gold" },
        { label: "Fully Signed (GovCA PKI)", value: db.documents.filter(d => d.lifecycleState === "FullySigned").length, cls: "" },
        { label: "Declared Immutable Record", value: db.documents.filter(d => d.isDeclaredRecord).length, cls: "" },
        { label: "Dispatched / Closed", value: db.documents.filter(d => d.lifecycleState === "DispatchedRecorded").length, cls: "fill-navy" }
      ]);

      renderStatTable("chartUnits", "ICT Placement Unit", placementUnits.map(u => ({
        label: `${u.name} (${u.code})`,
        value: db.documents.filter(d => d.owningUnitId === u.id).length,
        cls: u.code === "NCG-ICT-ATT" ? "" : "fill-navy"
      })));

      renderStatTable("chartAudit", "Event Category", [
        { label: "Authorized / Successful Operations", value: db.auditEvents.filter(e => e.result === "Success" || e.result === "Allow").length, cls: "" },
        { label: "Access Denials (ABAC / DPA 2019)", value: db.auditEvents.filter(e => e.result === "Deny").length, cls: "fill-red" },
        { label: "Malicious Uploads Quarantined", value: db.auditEvents.filter(e => e.result === "Quarantined").length, cls: "fill-gold" },
        { label: "Total Hash-Chained Audit Entries", value: db.auditEvents.length, cls: "fill-navy" }
      ]);

    // Compact Bottom Enterprise Status Bar
    document.getElementById("statusBar").innerHTML = `
    <span>Records: <strong>${db.documents.length}</strong></span>
    <span>Declared Masters: <strong>${declaredDocsTotal}</strong></span>
    <span>Active Tasks: <strong>${activeAllTasks.length}</strong></span>
    <span>GovCA Signed: <strong>${db.signatures.length}</strong></span>
    <span>Folders on Loan: <strong>${onLoanCount}</strong></span>
    <span>Audit Chain: <strong>${chain.isIntact ? "INTACT" : "TAMPERED"}</strong></span>
  `;
  }

  // ============================================================================
  // SUB-TAB & AUDIT VERIFY HANDLERS
  // ============================================================================

  document.getElementById("verifyAuditBtn").addEventListener("click", async () => {
    const res = await verifyAuditChain();
    document.getElementById("auditChainBanner").textContent = res.message;
    showToast(res.message, !res.isIntact);
  });

  // Sub-Tab Switching
  document.querySelectorAll(".subtab-bar").forEach(bar => {
    bar.querySelectorAll(".subtab").forEach(tab => {
      tab.addEventListener("click", () => activateSubtab(bar.dataset.tabGroup, tab.dataset.tab));
    });
  });

  function syncModalDeclareButton(doc) {
    const btn = document.getElementById("modalDeclareToggleBtn");
    if (doc.isDeclaredRecord) {
      btn.textContent = "Undeclare";
      btn.className = "btn btn-gold";
    } else {
      btn.textContent = "Declare";
      btn.className = "btn btn-green";
    }
  }

  window.openDocument = async (docId) => {
    const doc = state.db.documents.find(d => d.documentId === docId);
    if (!doc) return;
    const actor = currentActor();
    const check = canAccessDocument(doc, actor, isMfa());
    await appendAudit("DOCUMENT_VIEW", "Document", check.allowed ? "Allow" : "Deny", `${actor.fullName} -> ${doc.documentReference}: ${check.reason}`);
    await renderAll();
    if (!check.allowed) return showToast(check.reason, true);

    state.openModalDocId = doc.documentId;
    document.getElementById("modalTitle").textContent = `${doc.documentReference} — ${doc.title}`;
    document.getElementById("modalMeta").textContent = `Classification: ${doc.sensitivity} | State: ${doc.lifecycleState} | Access: ${check.reason}`;
    document.getElementById("modalContent").textContent = doc.content;
    document.getElementById("editDocBox").classList.add("hidden");
    document.getElementById("deleteVerifyBox").classList.add("hidden");
    document.getElementById("deleteReasonInput").value = "";
    document.getElementById("deleteConfirmInput").value = "";
    syncModalDeclareButton(doc);
    document.getElementById("docModal").classList.remove("hidden");
  };

  function closeDocModal() {
    state.openModalDocId = null;
    document.getElementById("editDocBox").classList.add("hidden");
    document.getElementById("deleteVerifyBox").classList.add("hidden");
    document.getElementById("docModal").classList.add("hidden");
  }

  window.declareRecord = async (docId) => {
    const doc = state.db.documents.find(d => d.documentId === docId);
    if (!doc || doc.isDeclaredRecord) return showToast("Record is already declared.");
    doc.isDeclaredRecord = true;
    doc.lifecycleState = "DeclaredRecord";
    await appendAudit("RECORD_DECLARED", "RecordDeclaration", "Success", `${currentActor().fullName} declared ${doc.documentReference} as official record`);
    showToast(`Declared ${doc.documentReference} as an official record.`);
    await renderAll();
  };

  window.undeclareRecord = async (docId) => {
    const doc = state.db.documents.find(d => d.documentId === docId);
    if (!doc || !doc.isDeclaredRecord) return showToast("Record is not currently declared.");
    doc.isDeclaredRecord = false;
    doc.lifecycleState = "UnderReview";
    await appendAudit("RECORD_UNDECLARED", "RecordDeclaration", "Success", `${currentActor().fullName} undeclared ${doc.documentReference} back to editable review state`);
    showToast(`Undeclared ${doc.documentReference} — document is now editable again.`);
    await renderAll();
  };

  window.actOnTask = async (taskId, mode) => {
    const task = state.db.tasks.find(t => t.id === taskId);
    if (!task) return;
    const actor = currentActor();
    const wf = state.db.workflowDefs.find(w => w.code === task.workflowCode);

    if (mode === "Triage") {
      task.status = "Acknowledged";
      task.instructions += ` | Triaged by ${actor.fullName} (no impersonation)`;
      await appendAudit("SECRETARIAT_TRIAGE", "WorkflowTask", "Success", `${actor.fullName} triaged ${task.stageName}`);
      showToast("Task acknowledged and queued for Director ICT.");
    } else if (mode === "Return") {
      task.status = "Completed";
      const prevIdx = Math.max(0, task.stageIndex - 1);
      const prevStage = wf.stages[prevIdx];
      state.db.tasks.push({
        id: `tsk-${Date.now()}`, workflowCode: wf.code, stageIndex: prevIdx, documentId: task.documentId,
        stageName: `${prevStage.stageName} (Returned)`, targetPosCode: prevStage.targetPositionCode,
        allowSecretariat: prevStage.allowSecretariat, status: "Pending",
        instructions: `Returned by ${actor.fullName} for missing enclosures / correction.`, sentAt: new Date().toISOString()
      });
      await appendAudit("WORKFLOW_RETURNED", "WorkflowTask", "Success", `${actor.fullName} returned task to ${prevStage.targetPositionCode}`);
      showToast(`Returned task to ${prevStage.stageName}.`);
    } else {
      task.status = "Completed";
      const nextIdx = task.stageIndex + 1;
      if (wf && nextIdx < wf.stages.length) {
        const nextStage = wf.stages[nextIdx];
        state.db.tasks.push({
          id: `tsk-${Date.now()}`, workflowCode: wf.code, stageIndex: nextIdx, documentId: task.documentId,
          stageName: nextStage.stageName, targetPosCode: nextStage.targetPositionCode,
          allowSecretariat: nextStage.allowSecretariat, status: "Pending",
          instructions: `Routed by ${actor.fullName} from '${task.stageName}'.`, sentAt: new Date().toISOString()
        });
        await appendAudit("WORKFLOW_ADVANCED", "WorkflowTask", "Success", `${actor.fullName} approved & routed to ${nextStage.targetPositionCode}`);
        showToast(`Routed to ${nextStage.stageName} [${nextStage.targetPositionCode}].`);
      } else {
        const doc = state.db.documents.find(d => d.documentId === task.documentId);
        if (doc) doc.lifecycleState = "DispatchedRecorded";
        await appendAudit("WORKFLOW_COMPLETED", "WorkflowTask", "Success", `${actor.fullName} dispatched & closed workflow ${wf?.code}`);
        showToast("Workflow dispatched and closed.");
      }
    }
    saveDb();
    await renderAll();
  };

  window.togglePhysical = async (barcode) => {
    const asset = state.db.physicalAssets.find(p => p.barcode === barcode);
    if (!asset) return;
    const checkingOut = asset.status === "InRegistry";
    asset.status = checkingOut ? "OnLoan" : "InRegistry";
    await appendAudit(checkingOut ? "PHYSICAL_FILE_CHECKOUT" : "PHYSICAL_FILE_RETURNED", "PhysicalAsset", "Success",
      `${barcode} ${checkingOut ? "checked out to" : "returned by"} ${currentActor().fullName}`);
    showToast(`${barcode} ${checkingOut ? "checked out" : "returned to ICT Registry"}.`);
    await renderAll();
  };

  // Collapsible #14532D Sidebar Drawer
  const sidebarEl = document.getElementById("sidebar");
  const backdropEl = document.getElementById("sidebarBackdrop");
  const menuToggleBtn = document.getElementById("menuToggleBtn");

  function openSidebar() {
    sidebarEl.classList.remove("collapsed");
    backdropEl.classList.remove("hidden");
    menuToggleBtn.setAttribute("aria-expanded", "true");
  }
  function closeSidebar() {
    sidebarEl.classList.add("collapsed");
    backdropEl.classList.add("hidden");
    menuToggleBtn.setAttribute("aria-expanded", "false");
  }

  menuToggleBtn.addEventListener("click", () => sidebarEl.classList.contains("collapsed") ? openSidebar() : closeSidebar());
  document.getElementById("sidebarCloseBtn").addEventListener("click", closeSidebar);
  backdropEl.addEventListener("click", closeSidebar);
  document.addEventListener("keydown", e => { if (e.key === "Escape") closeSidebar(); });

  document.getElementById("logoutBtn").addEventListener("click", async () => {
    await appendAudit("OFFICER_LOGOUT", "Session", "Success", `${currentActor()?.fullName || "Officer"} signed out`);
    localStorage.removeItem(SESSION_KEY);
    sessionStorage.removeItem(SESSION_KEY);
    window.location.href = "login.html";
  });

  document.querySelectorAll(".nav-btn").forEach(btn => {
    btn.addEventListener("click", () => switchView(btn.dataset.view));
  });

  document.getElementById("actorSelect").addEventListener("change", renderAll);
  document.getElementById("mfaToggle").addEventListener("change", renderAll);
  document.getElementById("closeModalBtn").addEventListener("click", closeDocModal);

  // Modal Download Button
  document.getElementById("modalDownloadBtn").addEventListener("click", async () => {
    const doc = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (!doc) return;

    const digest = await sha256Hex(`${doc.documentReference}|${doc.content}`);
    const fileText = [
      "NAROK COUNTY GOVERNMENT — ICT INDUSTRIAL ATTACHMENT EDRMS",
      "==========================================================",
      `Reference      : ${doc.documentReference}`,
      `Title          : ${doc.title}`,
      `Classification : ${doc.sensitivity}`,
      `Lifecycle State: ${doc.lifecycleState}`,
      `SHA-256 Digest : ${digest}`,
      `Downloaded By  : ${currentActor()?.fullName || "Officer"}`,
      `Downloaded At  : ${new Date().toISOString()}`,
      "----------------------------------------------------------",
      "",
      doc.content
    ].join("\n");

    const safeName = doc.documentReference.replace(/[^A-Za-z0-9_-]/g, "_") + ".txt";
    const blob = new Blob([fileText], { type: "text/plain;charset=utf-8;" });
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download = safeName;
    link.click();

    await appendAudit("DOCUMENT_DOWNLOADED", "Document", "Success", `${currentActor()?.fullName} downloaded ${doc.documentReference}`);
    showToast(`Downloaded ${safeName}.`);
    await renderAll();
  });

  // Modal Edit Button
  document.getElementById("modalEditBtn").addEventListener("click", () => {
    const doc = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (!doc) return;
    if (doc.isDeclaredRecord) {
      showToast("This document is Declared. Click 'Undeclare' first to unlock editing.", true);
      return;
    }

    document.getElementById("deleteVerifyBox").classList.add("hidden");
    document.getElementById("editTitleInput").value = doc.title;
    document.getElementById("editSensitivitySelect").value = doc.sensitivity;
    document.getElementById("editContentInput").value = doc.content;
    document.getElementById("editDocBox").classList.remove("hidden");
    document.getElementById("editTitleInput").focus();
  });

  document.getElementById("cancelEditBtn").addEventListener("click", () => {
    document.getElementById("editDocBox").classList.add("hidden");
  });

  document.getElementById("saveEditBtn").addEventListener("click", async () => {
    const doc = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (!doc) return;

    const newTitle = document.getElementById("editTitleInput").value.trim();
    const newSens = document.getElementById("editSensitivitySelect").value;
    const newContent = document.getElementById("editContentInput").value.trim();

    if (!newTitle || !newContent) {
      showToast("Title and content cannot be empty.", true);
      return;
    }

    doc.title = newTitle;
    doc.sensitivity = newSens;
    doc.isSealed = newSens === "SealedHr";
    doc.content = newContent;

    await appendAudit("DOCUMENT_EDITED", "Document", "Success", `${currentActor()?.fullName} updated ${doc.documentReference}`);
    populateSelectors();
    document.getElementById("modalTitle").textContent = `${doc.documentReference} — ${doc.title}`;
    document.getElementById("modalMeta").textContent = `Classification: ${doc.sensitivity} | State: ${doc.lifecycleState}`;
    document.getElementById("modalContent").textContent = doc.content;
    document.getElementById("editDocBox").classList.add("hidden");
    showToast(`Saved changes to ${doc.documentReference}.`);
    await renderAll();
  });

  // Modal Declare / Undeclare Toggle Button
  document.getElementById("modalDeclareToggleBtn").addEventListener("click", async () => {
    const doc = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (!doc) return;

    if (doc.isDeclaredRecord) {
      await window.undeclareRecord(doc.documentId);
    } else {
      document.getElementById("editDocBox").classList.add("hidden");
      await window.declareRecord(doc.documentId);
    }

    const updated = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (updated) {
      document.getElementById("modalMeta").textContent = `Classification: ${updated.sensitivity} | State: ${updated.lifecycleState}`;
      syncModalDeclareButton(updated);
    }
  });

  // Modal Delete Button -> Opens Verification Step
  document.getElementById("modalDeleteBtn").addEventListener("click", () => {
    const doc = state.db.documents.find(d => d.documentId === state.openModalDocId);
    if (!doc) return;

    document.getElementById("editDocBox").classList.add("hidden");
    const warn = doc.isDeclaredRecord
      ? `WARNING: ${doc.documentReference} is a Declared Official Record. Deleting it requires a recorded justification and typing DELETE below.`
      : `You are about to permanently remove ${doc.documentReference} (${doc.title}). Enter a reason and type DELETE to verify.`;
    document.getElementById("deleteVerifyText").textContent = warn;
    document.getElementById("deleteVerifyBox").classList.remove("hidden");
    document.getElementById("deleteReasonInput").focus();
  });

  document.getElementById("cancelDeleteBtn").addEventListener("click", () => {
    document.getElementById("deleteVerifyBox").classList.add("hidden");
    document.getElementById("deleteReasonInput").value = "";
    document.getElementById("deleteConfirmInput").value = "";
  });

  document.getElementById("confirmDeleteBtn").addEventListener("click", async () => {
    const docIdx = state.db.documents.findIndex(d => d.documentId === state.openModalDocId);
    if (docIdx === -1) return;

    const reason = document.getElementById("deleteReasonInput").value.trim();
    const typed = document.getElementById("deleteConfirmInput").value.trim();

    if (reason.length < 4) {
      showToast("Please provide a valid reason for deletion (at least 4 characters).", true);
      return;
    }
    if (typed !== "DELETE") {
      showToast("Verification failed: type DELETE in capital letters to confirm.", true);
      return;
    }

    const [removed] = state.db.documents.splice(docIdx, 1);
    // Clean up any open tasks referencing the deleted document
    state.db.tasks = state.db.tasks.filter(t => t.documentId !== removed.documentId);
    if (state.selectedDocId === removed.documentId) {
      state.selectedDocId = state.db.documents[0]?.documentId || null;
    }

    await appendAudit(
      "DOCUMENT_DELETED",
      "Document",
      "Success",
      `${currentActor()?.fullName} deleted ${removed.documentReference} (Verified DELETE). Reason: ${reason}`
    );

    populateSelectors();
    closeDocModal();
    showToast(`Deleted ${removed.documentReference}. Action logged in Audit Trail.`);
    await renderAll();
  });

  // Intake Form Submit
  document.getElementById("registryForm").addEventListener("submit", async e => {
    e.preventDefault();
    const out = document.getElementById("registryOutput");
    const fileName = document.getElementById("fileNameInput").value.trim();

    if (/\.(exe|bat|ps1|dll|vbs|cmd|msi)$/i.test(fileName)) {
      await appendAudit("MALICIOUS_UPLOAD_QUARANTINED", "Upload", "Quarantined", `Blocked executable file '${fileName}' (AT-09)`);
      out.textContent = `QUARANTINED: Executable payload '${fileName}' blocked per Section 10 / AT-09.`;
      activateSubtab("reg", "reg-receipt");
      showToast(`Upload '${fileName}' quarantined!`, true);
      await renderAll();
      return;
    }

    const seq = state.db.documents.length + 1;
    const ref = `NCG/ICT-ATT/2026/${String(seq).padStart(5, "0")}/DOC-01`;
    const docId = `doc-att-${Date.now()}`;
    const subject = document.getElementById("subjectInput").value.trim();
    const sensitivity = document.getElementById("sensitivitySelect").value;
    const sealed = document.getElementById("sealCheckbox").checked || sensitivity === "SealedHr";
    const owningUnitId = document.getElementById("unitSelect").value;
    const content = document.getElementById("contentInput").value.trim();
    const sender = document.getElementById("senderInput").value.trim();

    state.db.documents.push({
      documentId: docId, documentReference: ref, title: subject, sensitivity, isSealed: sealed,
      owningUnitId, lifecycleState: "Draft", isDeclaredRecord: false,
      content: `Sender: ${sender}\nFile: ${fileName}\n\n${content}`
    });

    state.db.tasks.push({
      id: `tsk-${Date.now()}`, workflowCode: "WF-ICT-ATT-APP", stageIndex: 0, documentId: docId,
      stageName: "Director ICT Intake & Slot Direction", targetPosCode: "POS-DIR-ICT", allowSecretariat: true,
      status: "Pending", instructions: `${ref} — ${subject} (From: ${sender})`, sentAt: new Date().toISOString()
    });

    const hash = await sha256Hex(`${ref}|${subject}|${Date.now()}`);
    out.textContent = JSON.stringify({
      attachmentReference: ref,
      receiptNumber: `RCPT-ICT-2026-${String(seq).padStart(5, "0")}`,
      publicTrackingCode: `TRK-ICT-${hash.slice(0, 6).toUpperCase()}`,
      barcode: `BC-ICT-ATT-2026-${String(seq).padStart(5, "0")}`,
      routedTo: "POS-DIR-ICT (Director of ICT & e-Government)",
      sealedDpa2019: sealed
    }, null, 2);

    state.selectedDocId = docId;
    await appendAudit("CORRESPONDENCE_REGISTERED", "Document", "Success", `Registered ${ref} (${subject}) & started WF-ICT-ATT-APP`);
    populateSelectors();
    e.target.reset();
    activateSubtab("reg", "reg-receipt");
    showToast(`Registered ${ref} and routed to Director ICT queue.`);
    await renderAll();
  });

  // Search
  document.getElementById("searchBtn").addEventListener("click", () => {
    const raw = document.getElementById("searchInput").value.trim().toLowerCase();
    const actor = currentActor();
    const mfa = isMfa();
    const terms = raw ? raw.split(/\s+/) : [];
    const expanded = new Set(terms);
    terms.forEach(t => (SYNONYMS[t] || []).forEach(s => expanded.add(s)));

    const hits = state.db.documents.filter(doc => {
      if (!canAccessDocument(doc, actor, mfa).allowed) return false;
      if (expanded.size === 0) return true;
      const hay = `${doc.documentReference} ${doc.title} ${doc.content}`.toLowerCase();
      return [...expanded].some(t => hay.includes(t));
    });

    document.getElementById("searchResultsBody").innerHTML = hits.length
      ? hits.map(h => `<tr>
        <td><code>${h.documentReference}</code></td>
        <td><strong>${h.title}</strong></td>
        <td><span class="label ${h.isSealed ? "label-red" : "label-green"}">${h.sensitivity}</span></td>
        <td>${h.content.slice(0, 120)}...</td>
        <td><button type="button" class="btn btn-sm btn-green" onclick="openDocument('${h.documentId}')">Open</button></td>
      </tr>`).join("")
      : `<tr><td colspan="5" class="empty-cell">0 authorized matches returned (sealed student records hidden per DPA 2019).</td></tr>`;
  });

  // Register Physical Folder
  document.getElementById("physicalForm").addEventListener("submit", async e => {
    e.preventDefault();
    const seq = state.db.physicalAssets.length + 1;
    const barcode = `PHY-NCG-ICT-2026-${String(seq).padStart(6, "0")}`;
    state.db.physicalAssets.push({
      barcode, paperReference: document.getElementById("phyRefInput").value.trim(),
      building: document.getElementById("phyBuildingInput").value.trim(),
      room: document.getElementById("phyRoomInput").value.trim(),
      shelf: document.getElementById("phyShelfInput").value.trim(),
      digitizationStatus: "LINKED (300 PPI)", status: "InRegistry"
    });
    await appendAudit("PHYSICAL_ASSET_REGISTERED", "PhysicalAsset", "Success", `Issued barcode ${barcode} for physical attachee folder`);
    e.target.reset();
    activateSubtab("phy", "phy-register");
    showToast(`Issued barcode ${barcode}.`);
    await renderAll();
  });

  // GovCA Signing
  document.getElementById("signDocBtn").addEventListener("click", async () => {
    const actor = currentActor();
    const out = document.getElementById("signOutput");
    out.classList.remove("hidden");

    if (!isMfa()) {
      await appendAudit("SIGNING_DENIED_NO_MFA", "Signature", "Deny", `${actor.fullName} attempted GovCA signing without MFA`);
      out.textContent = "DENIED: MFA verification is mandatory for GovCA PKI signing (SIG-04).";
      return showToast("MFA required for PKI signing.", true);
    }
    if (!actor.canSignPki) {
      await appendAudit("SIGNING_DENIED_ROLE", "Signature", "Deny", `${actor.fullName} lacks PKI signing authority`);
      out.textContent = "DENIED: Only Director of ICT or ICT Attachment Coordinator holds PKI signing authority.";
      return showToast("Switch to Director of ICT or Coordinator to sign.", true);
    }

    const doc = state.db.documents.find(d => d.documentId === document.getElementById("signDocSelect").value);
    const digest = await sha256Hex(`${doc.documentReference}|${doc.content}`);
    const verifyCode = `NCG-VERIFY-${digest.slice(0, 8).toUpperCase()}`;
    const sig = {
      documentId: doc.documentId, documentReference: doc.documentReference, signerRoleTitle: actor.fullName,
      publicVerificationCode: verifyCode, certificateIssuer: "Government Certification Authority (GovCA / NPKI Kenya)",
      certificateSerial: `GOVCA-KE-2026-${digest.slice(8, 16).toUpperCase()}`, documentSha256: digest,
      trustedTimestamp: new Date().toISOString()
    };

    doc.lifecycleState = "FullySigned";
    state.db.signatures.unshift(sig);
    await appendAudit("DOCUMENT_PKI_SIGNED", "Signature", "Success", `${actor.fullName} signed ${doc.documentReference} (${verifyCode})`);
    out.textContent = JSON.stringify(sig, null, 2);
    showToast(`Signed with GovCA PKI — Code: ${verifyCode}`);
    await renderAll();
  });

  // Public Verification
  document.getElementById("verifyBtn").addEventListener("click", () => {
    const code = document.getElementById("verifyCodeInput").value.trim().toUpperCase();
    const out = document.getElementById("verifyOutput");
    out.classList.remove("hidden");
    const sig = state.db.signatures.find(s => s.publicVerificationCode.toUpperCase() === code);
    out.textContent = JSON.stringify(sig ? {
      found: true, signatureValid: true, integrityIntact: true,
      signer: sig.signerRoleTitle, certificateIssuer: sig.certificateIssuer,
      certificateSerial: sig.certificateSerial, signedAt: sig.trustedTimestamp,
      documentSha256: sig.documentSha256,
      status: "VALID — Narok County ICT Attachment document verified (personal student data withheld per SIG-08)."
    } : { found: false, signatureValid: false, status: "Code not found. Try NCG-VERIFY-ICTATT01." }, null, 2);
  });

  // Add ICT Unit
  document.getElementById("orgUnitForm").addEventListener("submit", async e => {
    e.preventDefault();
    const parentId = document.getElementById("parentUnitSelect").value;
    const parent = state.db.units.find(u => u.id === parentId);
    const code = document.getElementById("unitCodeInput").value.trim().toUpperCase();
    const name = document.getElementById("unitNameInput").value.trim();

    if (state.db.units.some(u => u.code === code)) return showToast(`Unit code ${code} already exists.`, true);

    state.db.units.push({
      id: `u-${Date.now()}`, parentId, depth: (parent?.depth || 0) + 1, code, name,
      unitType: document.getElementById("unitTypeSelect").value,
      officeLocation: document.getElementById("unitLocationInput").value.trim(), status: "Active"
    });

    await appendAudit("ORG_UNIT_CREATE", "OrganizationUnit", "Success", `Created level-${(parent?.depth || 0) + 1} ICT unit ${code} (${name})`);
    populateSelectors();
    e.target.reset();
    activateSubtab("org", "org-grid");
    showToast(`Added ICT unit ${code} at Level ${(parent?.depth || 0) + 1}.`);
    await renderAll();
  });

  init();
