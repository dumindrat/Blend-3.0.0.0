using Blend.DataService.Mapping;
using Blend.DataService.RejectLines;
using Blend.DataService.TeaCollection;
using Microsoft.Data.SqlClient;

namespace Blend.DataService.Tests.TeaCollection;

[TestClass]
public sealed class TeaCollectionDataServiceIntegrationTests
{
    [TestMethod]
    public void ReadProceduresAcceptParametersAndMapRows()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLEND_TEST_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set BLEND_TEST_SQL_CONNECTION_STRING to run this read-only SQL Server test.");
        var mapper = new DapperStoredProcedureMapper(() => new SqlConnection(connectionString));
        var service = new TeaCollectionDataService(mapper);
        var notes = service.GetCollectionNotes("all");
        service.GetLatestCollectionNote();
        service.GetStraightLines("all", "all", "all");
        if (notes.Count > 0) service.GetCollectionNotePrint(notes[0].Id);
        new RejectLineDataService(mapper, () => new SqlConnection(connectionString)).GetStraightLines("all", 1);
    }

    [TestMethod]
    public void AdjustmentHistoryQueryRunsAgainstSqlServer()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLEND_TEST_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set BLEND_TEST_SQL_CONNECTION_STRING to run this read-only SQL Server test.");
        var mapper = new DapperStoredProcedureMapper(() => new SqlConnection(connectionString));
        var service = new RejectLineDataService(mapper, () => new SqlConnection(connectionString));
        var stock = service.GetStraightLines("all", 1).FirstOrDefault();
        var stockId = stock is not null && stock.Id > 0 && stock.Id <= int.MaxValue ? (int)stock.Id : int.MaxValue;
        service.GetAdjustments(stockId, 1);
    }
}
