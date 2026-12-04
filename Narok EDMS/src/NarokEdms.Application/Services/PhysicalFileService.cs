using NarokEdms.Application.Interfaces;
using NarokEdms.Domain.Entities;
using NarokEdms.Domain.Enums;

namespace NarokEdms.Application.Services;

/// <summary>
/// Physical & Hybrid File Tracking Service (TOR Section 6.9, PHY-01..04, AT-07).
/// </summary>
public sealed class PhysicalFileService
{
    private readonly IEdmsStore _store;
    private readonly AuditService _audit;

    public PhysicalFileService(IEdmsStore store, AuditService audit)
    {
        _store = store;
        _audit = audit;
    }

    public PhysicalAsset RegisterPhysicalAsset(
        Guid? caseFileId,
        string paperReference,
        string building,
        string room,
        string shelf,
        string box,
        Guid custodianPositionId,
        Guid actorStaffId)
    {
        var seq = _store.PhysicalAssets.Count + 1;
        var asset = new PhysicalAsset
        {
            Barcode = $"PHY-NCG-{DateTimeOffset.UtcNow.Year}-{seq:D6}",
            CaseFileId = caseFileId,
            PaperReference = paperReference,
            Building = building,
            Room = room,
            Shelf = shelf,
            Box = box,
            CustodianPositionId = custodianPositionId,
            Status = PhysicalAssetStatus.InRegistry,
            DigitizationStatus = caseFileId.HasValue ? "LINKED_SURROGATE" : "NOT_SCANNED"
        };

        _store.PhysicalAssets.Add(asset);
        _audit.Record(actorStaffId, custodianPositionId, "PHYSICAL_ASSET_REGISTERED", "PhysicalAsset",
            asset.Id.ToString(), AuditResult.Success, $"Issued barcode {asset.Barcode} at {building}/{room}/{shelf}/{box}");
        return asset;
    }

    public PhysicalMovement CheckoutByBarcode(
        string barcode,
        Guid custodianStaffId,
        Guid borrowerStaffId,
        string destinationLocation,
        DateTimeOffset dueAt,
        string notes)
    {
        var asset = _store.PhysicalAssets.FirstOrDefault(a => a.Barcode == barcode)
            ?? throw new InvalidOperationException($"Physical asset barcode '{barcode}' not found.");

        if (asset.Status == PhysicalAssetStatus.OnLoan)
        {
            throw new InvalidOperationException($"Physical asset {barcode} is already checked out.");
        }

        var origin = $"{asset.Building}/{asset.Room}/{asset.Shelf}";
        asset.Status = PhysicalAssetStatus.OnLoan;
        asset.CurrentHolderStaffId = borrowerStaffId;
        asset.LoanDueAt = dueAt;

        var movement = new PhysicalMovement
        {
            PhysicalAssetId = asset.Id,
            MovementType = PhysicalMovementType.Checkout,
            FromStaffId = custodianStaffId,
            ToStaffId = borrowerStaffId,
            FromLocation = origin,
            ToLocation = destinationLocation,
            AcknowledgedAt = DateTimeOffset.UtcNow,
            DueAt = dueAt,
            Notes = notes
        };

        _store.PhysicalMovements.Add(movement);
        _audit.Record(custodianStaffId, asset.CustodianPositionId, "PHYSICAL_FILE_CHECKOUT", "PhysicalAsset",
            asset.Id.ToString(), AuditResult.Success, $"Handed over {barcode} to {borrowerStaffId}; due {dueAt:O}");
        return movement;
    }

    public IReadOnlyList<PhysicalAsset> FlagOverdueLoans(DateTimeOffset? asOf = null)
    {
        var now = asOf ?? DateTimeOffset.UtcNow;
        var overdue = new List<PhysicalAsset>();

        foreach (var asset in _store.PhysicalAssets.Where(a =>
                     a.Status == PhysicalAssetStatus.OnLoan && a.LoanDueAt.HasValue && a.LoanDueAt.Value < now))
        {
            asset.Status = PhysicalAssetStatus.Overdue;
            overdue.Add(asset);
            _audit.Record(null, asset.CustodianPositionId, "PHYSICAL_FILE_OVERDUE", "PhysicalAsset",
                asset.Id.ToString(), AuditResult.Failure, $"Barcode {asset.Barcode} overdue since {asset.LoanDueAt:O}");
        }

        return overdue;
    }

    public PhysicalMovement ReturnByBarcode(string barcode, Guid receivedByCustodianStaffId, string notes)
    {
        var asset = _store.PhysicalAssets.FirstOrDefault(a => a.Barcode == barcode)
            ?? throw new InvalidOperationException($"Physical asset barcode '{barcode}' not found.");

        var previousHolder = asset.CurrentHolderStaffId;
        var homeLocation = $"{asset.Building}/{asset.Room}/{asset.Shelf}";
        asset.Status = PhysicalAssetStatus.InRegistry;
        asset.CurrentHolderStaffId = null;
        asset.LoanDueAt = null;

        var movement = new PhysicalMovement
        {
            PhysicalAssetId = asset.Id,
            MovementType = PhysicalMovementType.Return,
            FromStaffId = previousHolder,
            ToStaffId = receivedByCustodianStaffId,
            FromLocation = "Borrower Custody",
            ToLocation = homeLocation,
            AcknowledgedAt = DateTimeOffset.UtcNow,
            Notes = notes
        };

        _store.PhysicalMovements.Add(movement);
        _audit.Record(receivedByCustodianStaffId, asset.CustodianPositionId, "PHYSICAL_FILE_RETURNED", "PhysicalAsset",
            asset.Id.ToString(), AuditResult.Success, $"Returned {barcode} to {homeLocation}");
        return movement;
    }

    public IReadOnlyList<PhysicalMovement> GetCustodyHistory(string barcode)
    {
        var asset = _store.PhysicalAssets.FirstOrDefault(a => a.Barcode == barcode)
            ?? throw new InvalidOperationException("Physical asset not found.");
        return _store.PhysicalMovements
            .Where(m => m.PhysicalAssetId == asset.Id)
            .OrderBy(m => m.RecordedAt)
            .ToList();
    }
}

