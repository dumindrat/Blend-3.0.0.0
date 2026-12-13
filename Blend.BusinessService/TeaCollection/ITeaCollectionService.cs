using Blend.DataService.TeaCollection;

namespace Blend.BusinessService.TeaCollection;

public interface ITeaCollectionService
{
    IReadOnlyList<CollectionNoteRecord> GetCollectionNotes(string search);
    CollectionNoteRecord? GetLatestCollectionNote();
    IReadOnlyList<CollectionLineRecord> GetStraightLines(string boxNo, string lotNo, string invoice);
    IReadOnlyList<CollectionReportRecord> GetCollectionNotePrint(string collectionNoteNo);
    BusinessOperationResult CreateCollectionNote(string user);
    BusinessOperationResult MarkReceived(MarkCollectionRequest request);
    BusinessOperationResult SetStoreLocation(long purchaseId, string storeLocation, string user);
}

public sealed record MarkCollectionRequest(string CollectionNoteNo, long PurchaseId, bool StockReceived, DateTime? CollectionDate, string User);
