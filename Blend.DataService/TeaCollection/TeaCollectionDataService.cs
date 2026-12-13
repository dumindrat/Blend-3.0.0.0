using System;
using System.Collections.Generic;
using Blend.DataService.Mapping;

namespace Blend.DataService.TeaCollection;

public sealed class TeaCollectionDataService : ITeaCollectionDataService
{
    private readonly IStoredProcedureMapper _mapper;

    public TeaCollectionDataService(IStoredProcedureMapper mapper) =>
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));

    public IReadOnlyList<CollectionNoteRecord> GetCollectionNotes(string search) =>
        _mapper.Query<CollectionNoteRecord>("trn_CollectionNoteGet", new { Id = Search(search, nameof(search)) });

    public CollectionNoteRecord? GetLatestCollectionNote() =>
        _mapper.QuerySingleOrDefault<CollectionNoteRecord>("trn_CollectionNoteMaxGet");

    public IReadOnlyList<CollectionLineRecord> GetStraightLines(string boxNo, string lotNo, string invoice) =>
        _mapper.Query<CollectionLineRecord>("trn_CollectionNoteItemsGet", new { searchStr = Search(boxNo, nameof(boxNo)), LotNo = Search(lotNo, nameof(lotNo)), InvNo = Search(invoice, nameof(invoice)) });

    public IReadOnlyList<CollectionReportRecord> GetCollectionNotePrint(int noteId)
    {
        if (noteId <= 0) throw new ArgumentOutOfRangeException(nameof(noteId));
        return _mapper.Query<CollectionReportRecord>("rpt_CollectionNote", new { No = noteId });
    }

    public void CreateCollectionNote(string user)
    {
        ValidateUser(user);
        _mapper.Execute("trn_CollectionNoteInsert", new { User = user });
    }

    public void MarkCollectionNoteItem(CollectionNoteItemRecord item)
    {
        if (item is null) throw new ArgumentNullException(nameof(item));
        ValidateUser(item.User);
        if (item.PurchaseId <= 0 || (item.StockReceived && (item.CollectionNoteId <= 0 || !item.CollectionDate.HasValue)))
            throw new ArgumentException("A purchase ID and, when marking received, a collection note and date are required.", nameof(item));
        var affected = _mapper.Execute("trn_CollectionNoteUpdateLines", new { item.StockReceived, CollectionNoteNo = item.CollectionNoteId, item.PurchaseId, item.CollectionDate, item.User });
        EnsureUpdated(affected);
    }

    public void MarkStoreLocation(CollectionNoteItemRecord item)
    {
        if (item is null) throw new ArgumentNullException(nameof(item));
        ValidateUser(item.User);
        if (item.PurchaseId <= 0 || item.StoreLocation is null || item.StoreLocation.Length > 10)
            throw new ArgumentException("A purchase ID and store location of at most 10 characters are required.", nameof(item));
        var affected = _mapper.Execute("trn_CollectionNoteMarkStoreLocation", new { item.PurchaseId, item.StoreLocation, item.User });
        EnsureUpdated(affected);
    }

    private static void EnsureUpdated(int affected)
    {
        if (affected <= 0)
            throw new InvalidOperationException("The collection update did not report an affected row. Check the purchase line before retrying.");
    }

    private static string Search(string value, string name)
    {
        if (value is null) throw new ArgumentNullException(name);
        if (value.Length > 45) throw new ArgumentException("Search text must be at most 45 characters.", name);
        return value == "all" ? string.Empty : value;
    }

    private static void ValidateUser(string? user)
    {
        if (string.IsNullOrWhiteSpace(user) || user!.Length > 45)
            throw new ArgumentException("A user of at most 45 characters is required.", nameof(user));
    }
}
