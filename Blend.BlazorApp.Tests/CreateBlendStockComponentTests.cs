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
    public void BlendEditorUsesDrawerAndRetainsCreateAndCancelBehavior()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Create blend");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.AreEqual("0042B", page.Find("#blend-no").GetAttribute("value"));
        Assert.IsTrue(page.Find("#blend-no").HasAttribute("disabled"));
        Click(page, "Cancel");
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));

        Click(page, "Create blend");
        page.Find("#blend-contract").Change("3");
        page.Find("#blend-standard").Change("4");
        page.Find("#blend-export").Change("25");
        page.Find("#blend-date").Change("2026-12-01");
        page.Find("dialog form").Submit();
        Assert.IsNotNull(fixture.Blends.Created);
        Assert.AreEqual("0042B", fixture.Blends.Created.BlendNo);
        Assert.AreEqual(2, fixture.Blends.Created.CompanyId);
        Assert.AreEqual(25m, fixture.Blends.Created.ExportQty);
        Assert.IsTrue(page.Markup.Contains("Blend 0042B saved.", StringComparison.Ordinal));
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Click(page, "Lines");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
    }

    [TestMethod]
    public void DrawerPreservesManualNumberAndSupportsEscapeAndEdit()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Create blend");
        page.Find("dialog input[type=checkbox]").Change(false);
        Assert.IsFalse(page.Find("#blend-no").HasAttribute("disabled"));
        page.Find("#blend-no").Change("MANUAL");
        page.Find("dialog input[type=checkbox]").Change(true);
        Assert.AreEqual("0042B", page.Find("#blend-no").GetAttribute("value"));
        page.Find("dialog input[type=checkbox]").Change(false);
        Assert.AreEqual("MANUAL", page.Find("#blend-no").GetAttribute("value"));
        page.InvokeAsync(() => page.Instance.CancelFromDialogAsync()).GetAwaiter().GetResult();
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Click(page, "Edit");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.AreEqual("Edit blend", page.Find("#blend-dialog-title").TextContent.Trim());
        Click(page, "Cancel");
    }

    [TestMethod]
    public void PopulatedLinesDrawerKeepsListAndRemoveNavigationAccessible()
    {
        using var fixture = new Fixture();
        fixture.Blends.Details = [new() { BlendDetailId = 10, BoxNo = "BOX-1", Qty = 5 }];
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        var region = page.Find("dialog [role=region][aria-label='Blend lines']");
        Assert.AreEqual("0", region.GetAttribute("tabindex"));
        Assert.IsTrue(region.TextContent.Contains("BOX-1", StringComparison.Ordinal));
        Click(page, "Remove");
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Click(page, "Cancel");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-1", StringComparison.Ordinal));
        page.InvokeAsync(() => page.Instance.CancelFromDialogAsync()).GetAwaiter().GetResult();
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
    }

    [TestMethod]
    public void AddLinesLoadsAllStraightStockAndSearchStillFilters()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Click(page, "Add lines");
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Assert.AreEqual(("all", 2, "BoxNo"), fixture.Blends.Requests.Single());
        Assert.AreEqual("StraightLine", page.Find("#stock-mode").GetAttribute("value"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-stock-dialog"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        var stockRegion = page.Find("dialog [role=region][aria-labelledby=stock-results-heading]");
        Assert.IsTrue(stockRegion.QuerySelector("table")!.ClassList.Contains("blend-straight-stock-table"));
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
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-lines-drawer"));
        Click(page, "Add lines");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.AreEqual(("all", 2, "BoxNo"), fixture.Blends.Requests.Last());
        Assert.IsTrue(page.Find("dialog tbody").TextContent.Contains("BOX-ALL", StringComparison.Ordinal));
    }

    [TestMethod]
    public void StockDrawerCanBeClosedAndReopened()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Click(page, "Add lines");
        page.InvokeAsync(() => page.Instance.CancelFromDialogAsync()).GetAwaiter().GetResult();
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Click(page, "Lines");
        Click(page, "Add lines");
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-stock-dialog"));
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
            Context.JSInterop.SetupModule("./Components/Pages/CreateBlend.razor.js").Mode = JSRuntimeMode.Loose;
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
        public BlendRecord? Created { get; private set; }
        public IReadOnlyList<BlendDetailRecord> Details { get; set; } = [];
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => [new() { Id = 1, BlendNo = "BLEND-1", Contract = 3, Standard = 4 }];
        public BlendDetails GetBlendById(long id) => new(Details, Details.Sum(item => item.Qty), 0);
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
        public string CreateBlend(BlendRecord blend) { Created = blend; return blend.BlendNo!; }
        public void UpdateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void DeleteBlend(long blendId) => throw new NotSupportedException();
        public void AddItem(BlendItemRecord item) => throw new NotSupportedException();
        public void RemoveItem(BlendItemRecord item) => throw new NotSupportedException();
        public void EnableTeaBoard(long blendId, string user) => throw new NotSupportedException();
        public void DisableTeaBoard(long blendId, string user) => throw new NotSupportedException();
    }

    private sealed class FakeDocuments : IDocumentService
    {
        public DocumentNo GetDocumentNo(int docType, int companyId) => new() { FormattedDocNo = "0042B" };
        public IReadOnlyList<DocumentNo> GetDocumentData() => throw new NotSupportedException();
        public IReadOnlyList<DocumentNo> GetDocumentDataByModule(int moduleId, int companyId) => throw new NotSupportedException();
        public BusinessOperationResult ResetDocumentNo(DocumentNo documentInfo) => throw new NotSupportedException();
        public bool IncrementDocumentNo(int docType) => throw new NotSupportedException();
    }

    private sealed class FakeContracts : IContractService
    {
        public IReadOnlyList<BuyerContract> GetContractList(string searchText, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<BuyerContract> GetOpenContractList(int companyId) => [new() { ContractId = 3, ContractName = "Contract" }];
        public BusinessOperationResult CreateContract(BuyerContract contract) => throw new NotSupportedException();
        public BusinessOperationResult UpdateContract(BuyerContract contract) => throw new NotSupportedException();
        public BusinessOperationResult DeleteContract(BuyerContract contract) => throw new NotSupportedException();
        public BuyerContract GetContractById(int id) => throw new NotSupportedException();
        public IReadOnlyList<BuyerContractDetail> GetBuyerContractDetailById(long contractId) => [new() { ContractId = 3, StandardId = 4, StandardName = "Standard" }];
        public IReadOnlyList<TeaStandardForContract> GetAvailableStandardsById(long contractId) => throw new NotSupportedException();
        public IReadOnlyList<TeaStandardForContract> GetAvailableStandardsByIdAndSearchStr(long contractId, string searchText, int companyId) => throw new NotSupportedException();
        public BusinessOperationResult CreateBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public BusinessOperationResult UpdateBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public BusinessOperationResult DeleteBuyerContractDetail(BuyerContractDetail detail) => throw new NotSupportedException();
        public IReadOnlyList<BlendNoByCon> GetBlendListByConAndStanList(int contractId, int standardId) => [];
    }
}
