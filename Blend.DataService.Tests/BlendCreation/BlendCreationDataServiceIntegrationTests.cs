using Blend.DataService.BlendCreation;
using Blend.DataService.Mapping;
using Microsoft.Data.SqlClient;

namespace Blend.DataService.Tests.BlendCreation;

[TestClass]
public sealed class BlendCreationDataServiceIntegrationTests
{
    [TestMethod]
    public void ReadProceduresAcceptVerifiedParametersAndMapRows()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLEND_TEST_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Set BLEND_TEST_SQL_CONNECTION_STRING to run this read-only SQL Server test.");

        var service = new BlendCreationDataService(new DapperStoredProcedureMapper(() => new SqlConnection(connectionString)), () => new SqlConnection(connectionString));
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT TOP (1) CompanyId FROM blend_header WHERE CompanyId > 0 ORDER BY Id DESC";
        var companyValue = command.ExecuteScalar();
        if (companyValue is null || companyValue is DBNull) Assert.Inconclusive("A blend company is required to exercise data mapping.");
        var company = Convert.ToInt32(companyValue);
        var blends = service.GetBlends("", company);
        service.SearchStraightLineStock("", company, "BoxNo");
        service.SearchStraightLineStock("", company, "LotNo");
        service.SearchStraightLineStock("", company, "InvoiceNo");
        service.GetBlendStock("", company);
        service.GetStraightLineStockByBoxNo("__not_found__");
        service.GetAllocationsByBoxNo("__not_found__");
        service.GetQuickSearchItems();
        if (blends.Count > 0)
        {
            var blend = blends[0];
            Assert.IsTrue(blend.Id > 0);
            Assert.IsFalse(string.IsNullOrEmpty(blend.BlendNo));
            service.GetBlendDetails(blend.Id);
            service.GetBlendInfo(blend.Id);
            service.GetAllocations(blend.Id, "BB");
            service.GetBlendsByContractAndStandard(blend.Contract, blend.Standard);
        }
        else
        {
            service.GetBlendDetails(0);
            service.GetBlendInfo(0);
            service.GetAllocations(0, "BB");
            service.GetBlendsByContractAndStandard(0, 0);
        }
    }
}
