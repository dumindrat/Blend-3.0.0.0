using System.Collections.Generic;

namespace Blend.DataService.TeaCollection;

public interface ITeaCollectionDataService
{
    IReadOnlyList<CollectionNoteRecord> GetCollectionNotes(string search);
    CollectionNoteRecord? GetLatestCollectionNote();
    IReadOnlyList<CollectionLineRecord> GetStraightLines(string boxNo, string lotNo, string invoice);
    IReadOnlyList<CollectionReportRecord> GetCollectionNotePrint(int noteId);
    void CreateCollectionNote(string user);
    void MarkCollectionNoteItem(CollectionNoteItemRecord item);
    void MarkStoreLocation(CollectionNoteItemRecord item);
}
