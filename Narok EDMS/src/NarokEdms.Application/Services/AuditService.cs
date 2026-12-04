using System.Security.Cryptography;
using System.Text;
using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

public sealed record AuditVerificationResult(
    bool IsIntact,
    int TotalEvents,
    long? FirstTamperedSequence,
    string Message);

/// <summary>
/// Append-only, SHA-256 hash-chained tamper-evident audit service (TOR Section 10 & AT-14).
/// </summary>
public sealed class AuditService
{
    private const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";
    private readonly IEdmsStore _store;
    private readonly object _lock = new();

    public AuditService(IEdmsStore store)
    {
        _store = store;
    }

    public AuditEvent Record(
        Guid? actorStaffId,
        Guid? actorPositionId,
        string action,
        string resourceType,
        string resourceId,
        AuditResult result,
        string reason,
        int? resourceVersion = null,
        string sourceIp = "127.0.0.1")
    {
        lock (_lock)
        {
            var prev = _store.AuditEvents.LastOrDefault();
            var prevHash = prev?.EventHash ?? GenesisHash;
            var seq = (prev?.SequenceNumber ?? 0) + 1;

            var ev = new AuditEvent
            {
                SequenceNumber = seq,
                ActorStaffId = actorStaffId,
                ActorPositionId = actorPositionId,
                SourceIp = sourceIp,
                Action = action,
                ResourceType = resourceType,
                ResourceId = resourceId,
                ResourceVersion = resourceVersion,
                Result = result,
                Reason = reason,
                PreviousHash = prevHash,
                OccurredAt = DateTimeOffset.UtcNow
            };

            ev.EventHash = ComputeEventHash(ev);
            _store.AuditEvents.Add(ev);
            _store.SaveChanges();
            return ev;
        }
    }

    public AuditVerificationResult VerifyChainIntegrity()
    {
        lock (_lock)
        {
            var expectedPrev = GenesisHash;
            foreach (var ev in _store.AuditEvents.OrderBy(e => e.SequenceNumber))
            {
                if (!string.Equals(ev.PreviousHash, expectedPrev, StringComparison.Ordinal))
                {
                    return new AuditVerificationResult(
                        false,
                        _store.AuditEvents.Count,
                        ev.SequenceNumber,
                        $"Tampering detected at sequence #{ev.SequenceNumber}: broken previous-hash link.");
                }

                var recomputed = ComputeEventHash(ev);
                if (!string.Equals(ev.EventHash, recomputed, StringComparison.Ordinal))
                {
                    return new AuditVerificationResult(
                        false,
                        _store.AuditEvents.Count,
                        ev.SequenceNumber,
                        $"Tampering detected at sequence #{ev.SequenceNumber}: payload hash mismatch.");
                }

                expectedPrev = ev.EventHash;
            }

            return new AuditVerificationResult(
                true,
                _store.AuditEvents.Count,
                null,
                $"Audit chain verified intact across {_store.AuditEvents.Count} append-only entries.");
        }
    }

    public IReadOnlyList<AuditEvent> GetRecent(int limit = 100) =>
        _store.AuditEvents.OrderByDescending(e => e.SequenceNumber).Take(limit).ToList();

    private static string ComputeEventHash(AuditEvent ev)
    {
        var canonical = string.Join("|",
            ev.SequenceNumber,
            ev.Id,
            ev.ActorStaffId?.ToString() ?? "SYSTEM",
            ev.ActorPositionId?.ToString() ?? "NONE",
            ev.SourceIp,
            ev.Action,
            ev.ResourceType,
            ev.ResourceId,
            ev.ResourceVersion?.ToString() ?? "-",
            ev.Result,
            ev.Reason,
            ev.OccurredAt.ToUnixTimeMilliseconds(),
            ev.PreviousHash);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

