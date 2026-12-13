using Blend.DataService.TeaCollection;

namespace Blend.BusinessService.TeaCollection;

// The collection stored procedures have no company parameter, so callers must restrict access to authorised users.
public sealed class TeaCollectionService : ITeaCollectionService
{
    private readonly ITeaCollectionDataService _data;

    public TeaCollectionService(ITeaCollectionDataService data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public IReadOnlyList<CollectionNoteRecord> GetCollectionNotes(string search)
    {
        ArgumentNullException.ThrowIfNull(search);
        return _data.GetCollectionNotes(Normalize(search));
    }

    public CollectionNoteRecord? GetLatestCollectionNote() => _data.GetLatestCollectionNote();

    public IReadOnlyList<CollectionLineRecord> GetStraightLines(string boxNo, string lotNo, string invoice)
    {
        ArgumentNullException.ThrowIfNull(boxNo);
        ArgumentNullException.ThrowIfNull(lotNo);
        ArgumentNullException.ThrowIfNull(invoice);
        return _data.GetStraightLines(Normalize(boxNo), Normalize(lotNo), Normalize(invoice));
    }

    public IReadOnlyList<CollectionReportRecord> GetCollectionNotePrint(string collectionNoteNo)
    {
        ArgumentNullException.ThrowIfNull(collectionNoteNo);
        if (!TryParseNoteId(collectionNoteNo, out var id)) return [];
        return _data.GetCollectionNotePrint(id);
    }

    public BusinessOperationResult CreateCollectionNote(string user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!IsValidUser(user)) return BusinessOperationResult.Failure("A user of at most 45 characters is required.");
        _data.CreateCollectionNote(user.Trim());
        return BusinessOperationResult.Success();
    }

    public BusinessOperationResult MarkReceived(MarkCollectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.CollectionNoteNo);
        if (!IsValidUser(request.User)) return BusinessOperationResult.Failure("A user of at most 45 characters is required.");
        if (request.PurchaseId <= 0) return BusinessOperationResult.Failure("The purchase line is invalid.");
        if (!TryParseNoteId(request.CollectionNoteNo, out var noteId)) return BusinessOperationResult.Failure("The collection note number is invalid.");
        if (request.StockReceived && request.CollectionDate is null) return BusinessOperationResult.Failure("A collection date is required when stock is received.");

        try
        {
            _data.MarkCollectionNoteItem(new CollectionNoteItemRecord
            {
                StockReceived = request.StockReceived,
                CollectionNoteId = noteId,
                PurchaseId = request.PurchaseId,
                CollectionDate = request.StockReceived ? request.CollectionDate : null,
                User = request.User.Trim()
            });
            return BusinessOperationResult.Success();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not", StringComparison.OrdinalIgnoreCase))
        {
            return BusinessOperationResult.Failure(ex.Message);
        }
    }

    public BusinessOperationResult SetStoreLocation(long purchaseId, string storeLocation, string user)
    {
        ArgumentNullException.ThrowIfNull(storeLocation);
        if (!IsValidUser(user)) return BusinessOperationResult.Failure("A user of at most 45 characters is required.");
        if (purchaseId <= 0) return BusinessOperationResult.Failure("The purchase line is invalid.");
        var location = storeLocation.Trim();
        if (location.Length == 0) return BusinessOperationResult.Failure("A store location is required.");
        if (location.Length > 10) return BusinessOperationResult.Failure("The store location must be at most 10 characters.");

        try
        {
            _data.MarkStoreLocation(new CollectionNoteItemRecord { PurchaseId = purchaseId, StoreLocation = location, User = user.Trim() });
            return BusinessOperationResult.Success();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not", StringComparison.OrdinalIgnoreCase))
        {
            return BusinessOperationResult.Failure(ex.Message);
        }
    }

    private static string Normalize(string value)
    {
        var text = value.Trim();
        return string.Equals(text, "all", StringComparison.OrdinalIgnoreCase) ? string.Empty : text.Replace('~', '/');
    }

    private static bool IsValidUser(string? user) => !string.IsNullOrWhiteSpace(user) && user.Trim().Length <= 45;

    // Legacy note numbers look like "CN123"; the stored procedures take the integer id.
    private static bool TryParseNoteId(string noteNo, out int id)
    {
        var text = noteNo.Trim();
        if (text.StartsWith("CN", StringComparison.OrdinalIgnoreCase)) text = text[2..];
        return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out id) && id > 0;
    }
}
