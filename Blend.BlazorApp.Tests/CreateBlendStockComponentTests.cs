using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components.Pages;
using Blend.BusinessService;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Contracts;
using Blend.BusinessService.Documents;
using Blend.DataService.BlendCreation;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class CreateBlendStockComponentTests
{
    [TestMethod]
    public void AddLinesLoadsAllStraightStockAndSearchStillFilters()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Click(page, "Add lines");
        Assert.AreEqual(("all", 2, "BoxNo"), fixture.Blends.Requests.Single());
        Assert.AreEqual("StraightLine", page.Find("#stock-mode").GetAttribute("value"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-stock-dialog"));
        var stockRegion = page.Find("dialog [role=region][aria-labelledby=stock-results-heading]");
        Assert.AreEqual("0", stockRegion.GetAttribute("tabindex"));
        Assert.IsTrue(stockRegion.ClassList.Contains("operation-list-scroll"));
        Assert.AreEqual("Straight line stock", page.Find("#stock-results-heading").TextContent.Trim());
        Assert.IsTrue(stockRegion.QuerySelector("tbody")!.TextContent.Contains("BOX-ALL", StringComparison.Ordinal));

        page.Find("#stock-by").Change("LotNo");
        page.Find("#stock-search").Change("LOT-1");
        Click(page, "Search");
        Assert.AreEqual(("LOT-1", 2, "LotNo"), fixture.Blends.Requests.Last());
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-FILTERED", StringComparison.Ordinal));
        Click(page, "Add");
        Click(page, "Cancel");
        Assert.HasCount(2, fixture.Blends.Requests);
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-FILTERED", StringComparison.Ordinal));

        Click(page, "Back to lines");
        Click(page, "Add lines");
        Assert.AreEqual(("all", 2, "BoxNo"), fixture.Blends.Requests.Last());
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-ALL", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BlendBalanceUsesTheSameScrollableResultsRegion()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Click(page, "Add lines");
        page.Find("#stock-mode").Change("BlendBalance");
        Click(page, "Search");
        Assert.AreEqual(("all", 2), fixture.Blends.BalanceRequest);
        Assert.AreEqual("Blend balance stock", page.Find("#stock-results-heading").TextContent.Trim());
        var stockRegion = page.Find("dialog [role=region][aria-labelledby=stock-results-heading]");
        Assert.IsTrue(stockRegion.ClassList.Contains("operation-list-scroll"));
        Assert.IsTrue(stockRegion.QuerySelector("tbody")!.TextContent.Contains("BALANCE-1", StringComparison.Ordinal));
    }

    [TestMethod]
    public void InitialLoadFailureIsShownAndCanBeRetried()
    {
        using var fixture = new Fixture();
        fixture.Blends.Fail = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Click(page, "Add lines");
        Assert.IsTrue(page.Find("dialog [role=alert]").TextContent.Contains("Stock unavailable", StringComparison.Ordinal));
        Assert.IsFalse(page.Find("dialog").TextContent.Contains("No stock found", StringComparison.Ordinal));
        fixture.Blends.Fail = false;
        Click(page, "Search");
        Assert.AreEqual(("all", 2, "BoxNo"), fixture.Blends.Requests.Last());
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-ALL", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ChangedCompanyPreventsInitialStockRead()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        fixture.ChangeCompany();
        Click(page, "Add lines");
        Assert.IsEmpty(fixture.Blends.Requests);
        Assert.IsTrue(page.Find("dialog [role=alert]").TextContent.Contains("working company changed", StringComparison.Ordinal));
    }

    private static void Click(IRenderedComponent<CreateBlend> page, string text) =>
        page.FindAll(text == "Search" ? "dialog button" : "button").Single(button => button.TextContent.Trim() == text)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()).GetAwaiter().GetResult();

    private sealed class Fixture : IDisposable
    {
        private readonly BlendIdentityDbContext database;
        public Bunit.TestContext Context { get; } = new();
        public FakeBlends Blends { get; } = new();

        public Fixture()
        {
            var company = TestData.Company(2);
            database = new TestDatabaseFactory().CreateDbContext();
            database.Companies.Add(company);
            database.SaveChanges();
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule("./Components/Pages/Buyers.razor.js").Mode = JSRuntimeMode.Loose;
            Context.Services.AddSingleton(database);
            Context.Services.AddSingleton<IBlendCreationService>(Blends);
            Context.Services.AddSingleton<IContractService>(new FakeContracts());
            Context.Services.AddSingleton<IDocumentService>(new FakeDocuments());
            Context.Services.AddSingleton<AuthenticationStateProvider>(new FixedAuth(TestData.Principal(company.Id, true, "role-1")));
        }

        public void ChangeCompany() { database.Companies.Single().CompanyNumber = 3; database.SaveChanges(); }
        public void Dispose() { Context.Dispose(); database.Dispose(); }
    }

    private sealed class FixedAuth(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class FakeBlends : IBlendCreationService
    {
        public List<(string, int, string?)> Requests { get; } = [];
        public (string, int) BalanceRequest { get; private set; }
        public bool Fail { get; set; }
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => [new() { Id = 1, BlendNo = "BLEND-1" }];
        public BlendDetails GetBlendById(long id) => new([], 0, 0);
        public IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy)
        {
            Requests.Add((search, companyId, searchBy));
            if (Fail) throw new InvalidOperationException("Stock unavailable");
            return [new() { Id = 1, BoxNo = search == "all" ? "BOX-ALL" : "BOX-FILTERED", Packs = 1, Qty = 1, NetWeight = 1 }];
        }
        public StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo) => new(new() { Id = 1, BoxNo = boxNo, Packs = 1, Qty = 1, NetWeight = 1 }, null);
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) { BalanceRequest = (search, companyId); return [new() { Id = 2, ItemName = "BALANCE-1" }]; }
        public IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems() => throw new NotSupportedException();
        public string CreateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void UpdateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void DeleteBlend(long blendId) => throw new NotSupportedException();
        public void AddItem(BlendItemRecord item) => throw new NotSupportedException();
        public void RemoveItem(BlendItemRecord item) => throw new NotSupportedException();
        public void EnableTeaBoard(long blendId, string user) => throw new NotSupportedException();
        public void DisableTeaBoard(long blendId, string user) => throw new NotSupportedException();
    }

    private sealed class FakeDocuments : IDocumentService
    {
        public DocumentNo GetDocumentNo(int docType, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<DocumentNo> GetDocumentData() => throw new NotSupportedException();
        public IReadOnlyList<DocumentNo> GetDocumentDataByModule(int moduleId, int companyId) => throw new NotSupportedException();
        public BusinessOperationResult ResetDocumentNo(DocumentNo documentInfo) => throw new NotSupportedException();
        public bool IncrementDocumentNo(int docType) => throw new NotSupportedException();
    }

    private sealed class FakeContracts : IContractService
    {
        public IReadOnlyList<BuyerContract> GetContractList(string searchText, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<BuyerContract> GetOpenContractList(int companyId) => throw new NotSupportedException();
        public BusinessOperationResult CreateContract(BuyerContract contract) => throw new NotSupportedException();
        public BusinessOperationResult UpdateContract(BuyerContract contract) => throw new NotSupportedException();
        public BusinessOperationResult DeleteContract(BuyerContract contract) => throw new NotSupportedException();
        public BuyerContract GetContractById(int id) => throw new NotSupportedException();
        public IReadOnlyList<BuyerContractDetail> GetBuyerContractDetailById(long contractId) => throw new NotSupportedException();
        public IReadOnlyList<TeaStandardForContract> GetAvailableStandardsById(long contractId) => throw new NotSupportedException();
        public IReadOnlyList<TeaStandardForContract> GetAvailableStandardsByIdAndSearchStr(long contractId, string searchText, int companyId) => throw new NotSupportedException();
        public BusinessOperationResult CreateBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public BusinessOperationResult UpdateBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public BusinessOperationResult DeleteBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public IReadOnlyList<BlendNoByCon> GetBlendListByConAndStanList(int contractId, int standardId) => throw new NotSupportedException();
    }
}
