using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Policy;
using NarokEdms.Domain.Enums;
using TaskStatus = NarokEdms.Domain.Enums.TaskStatus;

namespace NarokEdms.Application.Services;

public sealed record SearchHit(
    Guid DocumentId,
    string DocumentReference,
    string Title,
    string Sensitivity,
    string LifecycleState,
    string Snippet);

public sealed record DepartmentalMetrics(
    string DepartmentCode,
    string DepartmentName,
    int ActiveWorkflows,
    int OverdueTasks,
    int DeclaredRecords,
    int PhysicalFilesOnLoan);

public sealed record ExecutiveDashboardSummary(
    int TotalCaseFiles,
    int TotalDocuments,
    int DeclaredRecordsCount,
    int ActiveTasks,
    int OverdueTasks,
    int PhysicalFilesOnLoan,
    int PhysicalFilesOverdue,
    int SignedDocumentsCount,
    int QuarantinedUploadsCount,
    bool AuditChainIntact,
    List<DepartmentalMetrics> ByDepartment);

/// <summary>
/// 100% Security-Trimmed Search (SRC-01..04, AT-02, AT-11) & Non-Leaking Managerial Dashboards (ANA-01..04).
/// Includes configurable English/Kiswahili terminology synonyms (SRC-03).
/// </summary>
public sealed class SearchAndAnalyticsService
{
    private static readonly Dictionary<string, string[]> EnglishKiswahiliSynonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["attachment"] = new[] { "attachee", "internship", "kiambatisho", "placement", "mafunzo" },
        ["kiambatisho"] = new[] { "attachment", "attachee", "placement", "mafunzo" },
        ["student"] = new[] { "mwanafunzi", "attachee", "university", "college" },
        ["mwanafunzi"] = new[] { "student", "attachee", "university" },
        ["certificate"] = new[] { "cheti", "completion", "clearance" },
        ["cheti"] = new[] { "certificate", "completion", "clearance" },
        ["logbook"] = new[] { "assessment", "evaluation", "kitabu" },
        ["letter"] = new[] { "barua", "introduction", "placement" },
        ["barua"] = new[] { "letter", "introduction", "placement" },
        ["nita"] = new[] { "insurance", "indemnity", "medical", "confidential" }
    };

    private readonly IEdmsStore _store;
    private readonly IObjectStore _objectStore;
    private readonly AccessControlEngine _policy;
    private readonly AuditService _audit;

    public SearchAndAnalyticsService(
        IEdmsStore store,
        IObjectStore objectStore,
        AccessControlEngine policy,
        AuditService audit)
    {
        _store = store;
        _objectStore = objectStore;
        _policy = policy;
        _audit = audit;
    }

    /// <summary>
    /// SRC-02 & AT-02/AT-11: Unauthorized records MUST NOT be discoverable by content, title, snippet, or existence.
    /// </summary>
    public IReadOnlyList<SearchHit> Search(
        string query,
        Guid actorStaffId,
        bool mfaVerified = false,
        Guid? filterUnitId = null)
    {
        var expandedTerms = ExpandQueryTerms(query);
        var hits = new List<SearchHit>();

        foreach (var idx in _store.SearchIndexReferences)
        {
            if (filterUnitId.HasValue && idx.OwningUnitId != filterUnitId.Value) continue;

            var doc = _store.Documents.FirstOrDefault(d => d.Id == idx.DocumentId);
            if (doc is null) continue;

            // Mandatory security trimming BEFORE matching or snippet creation (SRC-02)
            var decision = _policy.EvaluateDocumentAccess(
                new AccessContext(actorStaffId, "VIEW_CONTENT", mfaVerified), doc);
            if (!decision.Allowed || !decision.ContentVisible)
            {
                continue;
            }

            if (expandedTerms.Count == 0 ||
                expandedTerms.Any(t => idx.IndexedText.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                                       doc.DocumentReference.Contains(t, StringComparison.OrdinalIgnoreCase)))
            {
                var snippet = idx.IndexedText.Length > 140
                    ? idx.IndexedText[..140] + "..."
                    : idx.IndexedText;

                hits.Add(new SearchHit(
                    doc.Id,
                    doc.DocumentReference,
                    doc.Title,
                    doc.SensitivityLevel.ToString(),
                    doc.LifecycleState.ToString(),
                    snippet));
            }
        }

        _audit.Record(actorStaffId, null, "SECURITY_TRIMMED_SEARCH", "SearchIndex", query,
            AuditResult.Success, $"Returned {hits.Count} authorized hit(s) for query '{query}'.");
        return hits;
    }

    /// <summary>ANA-01..04: Aggregate managerial metrics WITHOUT exposing any sensitive case titles or content.</summary>
    public ExecutiveDashboardSummary GetDashboardSummary()
    {
        var now = DateTimeOffset.UtcNow;
        var departments = _store.OrganizationUnits
            .Where(u => u.UnitType is OrgUnitType.Unit or OrgUnitType.Section or OrgUnitType.Directorate)
            .ToList();

        var byDept = departments.Select(dept =>
        {
            var unitIds = CollectSubtreeIds(dept.Id);
            var deptCaseIds = _store.CaseFiles.Where(c => unitIds.Contains(c.OwningUnitId)).Select(c => c.Id).ToHashSet();
            var deptWfIds = _store.WorkflowInstances.Where(w => deptCaseIds.Contains(w.CaseFileId) && w.CompletedAt is null).Select(w => w.Id).ToHashSet();
            var overdueTasks = _store.Tasks.Count(t =>
                deptWfIds.Contains(t.WorkflowInstanceId) &&
                t.Status is not (TaskStatus.Completed or TaskStatus.Recalled) &&
                t.DueAt.HasValue && t.DueAt.Value < now);
            var declared = _store.RecordDeclarations.Count(r => unitIds.Contains(r.CustodianUnitId));
            var onLoan = _store.PhysicalAssets.Count(p =>
                p.CaseFileId.HasValue && deptCaseIds.Contains(p.CaseFileId.Value) &&
                p.Status is PhysicalAssetStatus.OnLoan or PhysicalAssetStatus.Overdue);

            return new DepartmentalMetrics(dept.Code, dept.Name, deptWfIds.Count, overdueTasks, declared, onLoan);
        }).ToList();

        var chain = _audit.VerifyChainIntegrity();
        return new ExecutiveDashboardSummary(
            _store.CaseFiles.Count,
            _store.Documents.Count,
            _store.RecordDeclarations.Count,
            _store.Tasks.Count(t => t.Status is not (TaskStatus.Completed or TaskStatus.Recalled)),
            _store.Tasks.Count(t => t.Status is not (TaskStatus.Completed or TaskStatus.Recalled) && t.DueAt.HasValue && t.DueAt.Value < now),
            _store.PhysicalAssets.Count(p => p.Status is PhysicalAssetStatus.OnLoan or PhysicalAssetStatus.Overdue),
            _store.PhysicalAssets.Count(p => p.Status == PhysicalAssetStatus.Overdue),
            _store.Signatures.Count,
            _objectStore.ListQuarantinedFiles().Count,
            chain.IsIntact,
            byDept);
    }

    private HashSet<Guid> CollectSubtreeIds(Guid rootId)
    {
        var ids = new HashSet<Guid> { rootId };
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var child in _store.OrganizationUnits.Where(u => u.ParentId == current))
            {
                if (ids.Add(child.Id)) queue.Enqueue(child.Id);
            }
        }
        return ids;
    }

    private static List<string> ExpandQueryTerms(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return new List<string>();
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in terms)
        {
            expanded.Add(term);
            if (EnglishKiswahiliSynonyms.TryGetValue(term, out var synonyms))
            {
                foreach (var syn in synonyms) expanded.Add(syn);
            }
        }
        return expanded.ToList();
    }
}

