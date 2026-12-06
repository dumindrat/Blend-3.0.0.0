using System.Reflection;
using Blend.DataService.BlendCreation;
using Blend.DataService.Mapping;

namespace Blend.DataService.Tests.BlendCreation;

[TestClass]
public sealed class BlendCreationDataServiceTests
{
    [TestMethod]
    public void ReadOperationsUseLiveProcedureParameters()
    {
        var mapper = new RecordingMapper();
        var service = new BlendCreationDataService(mapper, () => throw new InvalidOperationException());
        service.GetBlends("B", 2);
        Check(mapper, "trn_BlendGet", ("blendNo", "B"), ("CompanyId", 2));
        service.GetBlendsByContractAndStandard(3, 4);
        Check(mapper, "trn_BlendGetByContractAndStandard", ("ContractId", 3), ("StandardId", 4));
        service.GetBlendDetails(5);
        Check(mapper, "trn_BlendDetailGetById", ("id", 5L));
        service.GetBlendInfo(5);
        Check(mapper, "trn_BlendInfoGetById", ("blendId", 5L));
        service.GetBlendCloseSummary(5);
        Check(mapper, "trn_BlendCategorizeGetByBlendId", ("blendId", 5L));
        service.GetBlendExportStraightLines(5);
        Check(mapper, "trn_DownloadAsycudaDataL", ("BlendId", 5L));
        service.GetBlendExportBalances(5);
        Check(mapper, "trn_DownloadAsycudaDataB", ("BlendId", 5L));
        service.GetAllocations(5, "BB");
        Check(mapper, "trn_BlendAllocationsGetByBlendId", ("BlendId", 5L), ("ItemType", "BB"));
        service.GetAllocationsByBoxNo("BOX");
        Check(mapper, "trn_BlendAllocationsGetByBoxNo", ("BoxNo", "BOX"));
        service.SearchStraightLineStock("X", 2, "BoxNo");
        Check(mapper, "trn_TeaStockStraightLineSearch", ("serachString", "X"), ("searchType", 1), ("CompanyId", 2));
        service.SearchStraightLineStock("X", 2, "LotNo");
        Check(mapper, "trn_TeaStockStraightLineSearchByLotNo", ("serachString", "X"), ("CompanyId", 2));
        service.SearchStraightLineStock("X", 2, "InvoiceNo");
        Check(mapper, "trn_TeaStockStraightLineSearchByInvNo", ("serachString", "X"), ("CompanyId", 2));
        service.GetStraightLineStockByBoxNo("BOX");
        Check(mapper, "trn_TeaStockStraightGetByBoxNo", ("reservedNo", "BOX"));
        service.GetBlendStock("X", 2);
        Check(mapper, "trn_TeaStockBlendSearch", ("serachString", "X"), ("CompanyId", 2));
        service.GetQuickSearchItems();
        Assert.AreEqual("trn_BlendQuickSearchItems", mapper.Procedure);
        Assert.IsNull(mapper.Parameters);
        Assert.ThrowsExactly<ArgumentException>(() => service.SearchStraightLineStock("X", 2, "other"));
    }

    [TestMethod]
    public void SingleWritesUseVerifiedParametersAndPropagateFailures()
    {
        var mapper = new RecordingMapper();
        var service = new BlendCreationDataService(mapper, () => throw new InvalidOperationException());
        service.UpdateBlend(new BlendRecord { Id = 5, Contract = 3, Standard = 4, DateOfCompletion = "2026-01-01", ExportQty = 12, User = "user" });
        Check(mapper, "trn_BlendUpdate", ("BlendId", 5), ("ContractId", 3), ("StandardId", 4), ("completeDate", "2026-01-01"), ("ExpQty", 12m), ("User", "user"));
        service.SetTeaBoard(5, "user", false);
        Check(mapper, "trn_BlendEnableFalseTeaBoard", ("BlendId", 5L), ("User", "user"));
        service.SetTeaBoard(5, "user", true);
        Check(mapper, "trn_BlendEnableTeaBoard", ("BlendId", 5L), ("User", "user"));
        var error = new InvalidOperationException("database failure");
        mapper.Failure = error;
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(() => service.GetBlendStock("", 1)));
    }

    private static void Check(RecordingMapper mapper, string procedure, params (string Name, object? Value)[] parameters)
    {
        Assert.AreEqual(procedure, mapper.Procedure);
        var properties = mapper.Parameters!.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.AreEqual(parameters.Length, properties.Length);
        foreach (var (name, value) in parameters)
            Assert.AreEqual(value, properties.Single(property => property.Name == name).GetValue(mapper.Parameters), name);
    }

    private sealed class RecordingMapper : IStoredProcedureMapper
    {
        public string? Procedure { get; private set; }
        public object? Parameters { get; private set; }
        public Exception? Failure { get; set; }
        public T? QuerySingleOrDefault<T>(string procedureName, object? parameters = null) where T : class { Record(procedureName, parameters); return null; }
        public IReadOnlyList<T> Query<T>(string procedureName, object? parameters = null) { Record(procedureName, parameters); return []; }
        public int Execute(string procedureName, object? parameters = null) { Record(procedureName, parameters); return -1; }
        private void Record(string procedure, object? parameters)
        {
            if (Failure is not null) throw Failure;
            Procedure = procedure;
            Parameters = parameters;
        }
    }
}
