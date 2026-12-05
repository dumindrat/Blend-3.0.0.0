using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components.Pages;
using Blend.BlazorApp.Services;
using Blend.BusinessService;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Contracts;
using Blend.BusinessService.Documents;
using Blend.DataService.BlendCreation;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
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

    [TestMethod]
    public void MoreMenuListsOperationsAndClosesOnEscapeAndBackdrop()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Assert.AreEqual(0, page.FindAll("[role=menu]").Count);
        Click(page, "More");
        Assert.AreEqual("true", page.Find(".blend-more__toggle").GetAttribute("aria-expanded"));
        var items = page.FindAll("[role=menu] [role=menuitem]").Select(i => i.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "Production enable", "Download", "View Summary", "Stores InstructionSoon" }, items);
        Assert.IsTrue(page.FindAll("[role=menuitem]").Last().HasAttribute("disabled"));
        page.Find(".blend-more").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
        Assert.AreEqual(0, page.FindAll("[role=menu]").Count);
        Click(page, "More");
        page.Find(".blend-more__backdrop").Click();
        Assert.AreEqual(0, page.FindAll("[role=menu]").Count);
    }

    [TestMethod]
    public void MoreMenuProductionEnableOpensConfirmationAndViewSummaryOpensDrawer()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        Click(page, "Production enable");
        Assert.AreEqual(0, page.FindAll("[role=menu]").Count);
        Assert.AreEqual("Confirm blend status", page.Find("#blend-dialog-title").TextContent.Trim());
        Click(page, "Cancel");

        Click(page, "More");
        Click(page, "View Summary");
        Assert.AreEqual("Blend summary - BLEND-1", page.Find("#blend-dialog-title").TextContent.Trim());
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.IsFalse(page.Find("dialog").TextContent.Contains("Selected blend:", StringComparison.Ordinal));
        Assert.IsTrue(page.Find("dialog").TextContent.Contains("Close information is not available", StringComparison.Ordinal));
    }

    [TestMethod]
    public void SummaryDisplaysLegacyCloseFieldsGroupsAndAllocations()
    {
        using var fixture = new Fixture();
        fixture.Blends.Summary = new(
            new BlendCloseSummaryRecord { ExportQty = 100, LineQty = 110, Rate = 12, ClosedRate = 13, STDBB = 4, STDBG = 5, SiftedQty = 6, BL = 7, CloseDate = "12/01/2026", IsCancelRequest = true, IsShipment = false, IsConverted = true, IsPackGoodsCreate = true, PackGoodsCreateDate = "12/02/2026" },
            [new("MS-OL", [new() { BoxNo = "MS-BOX", SaleDate = "11/01/2026" }], 10, 25), new("PS", [new() { BoxNo = "PS-BOX", SaleDate = "11/02/2026" }], 20, 50), new("BL", [new() { BoxNo = "BB-BOX" }], 30, 75)],
            [new() { BlendNo = "DEST", Qty = 8 }]);
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "View Summary");
        var info = page.FindAll(".blend-trace-info > div").ToDictionary(row => row.QuerySelector("dt")!.TextContent.Trim(), row => row.QuerySelector("dd")!.TextContent.Trim());
        Assert.AreEqual(15, info.Count);
        Assert.AreEqual("100.00 kg", info["Export Qty"]);
        Assert.AreEqual("110.00 kg", info["Total Blend Qty"]);
        Assert.AreEqual("12.00", info["Rate"]);
        Assert.AreEqual("No", info["Blend Closed"]);
        Assert.AreEqual("13.00", info["Closed Rate"]);
        Assert.AreEqual("4.00 kg", info["STDBB"]);
        Assert.AreEqual("5.00 kg", info["STDBG"]);
        Assert.AreEqual("6.00 kg", info["SIFTED"]);
        Assert.AreEqual("7.00 kg", info["Blend Loss"]);
        Assert.AreEqual("12/01/2026", info["Close Date"]);
        Assert.AreEqual("Yes", info["Requested to Reverse the blend"]);
        Assert.AreEqual("No", info["Shipment done"]);
        Assert.AreEqual("Yes", info["Rate Converted"]);
        Assert.AreEqual("Yes", info["PackGoods Created"]);
        Assert.AreEqual("12/02/2026", info["PackGoods Created Date"]);
        var sections = page.FindAll(".blend-trace-section").ToArray();
        StringAssert.Contains(sections[1].TextContent, "MS-BOX");
        StringAssert.Contains(sections[1].TextContent, "25.00");
        StringAssert.Contains(sections[2].TextContent, "PS-BOX");
        StringAssert.Contains(sections[3].TextContent, "BB-BOX");
        StringAssert.Contains(sections[4].TextContent, "DEST");
        StringAssert.Contains(sections[4].TextContent, "8.00");
        Click(page, "Close");
        fixture.Blends.Summary = new(new BlendCloseSummaryRecord(), [], []);
        Click(page, "More"); Click(page, "View Summary");
        StringAssert.Contains(page.Find(".blend-trace-info").TextContent, "Not available");
        StringAssert.Contains(page.Find("dialog").TextContent, "No allocations.");
    }

    [TestMethod]
    public void SummaryRequiresAndRechecksCreateBlendPrintPermission()
    {
        using var fixture = new Fixture(admin: false, grantPrint: true);
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        Assert.IsFalse(page.FindAll("[role=menuitem]").Single(button => button.TextContent.Trim() == "View Summary").HasAttribute("disabled"));
        fixture.RevokePrint();
        Click(page, "View Summary");
        Assert.AreEqual(0, fixture.Blends.SummaryCalls);
        StringAssert.Contains(page.Markup, "no longer has the Create Blend Print permission");
        Click(page, "More");
        Assert.IsTrue(page.FindAll("[role=menuitem]").Single(button => button.TextContent.Trim() == "View Summary").HasAttribute("disabled"));
    }

    [TestMethod]
    public void SummaryRejectsBlendNoLongerInWorkingCompany()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        fixture.Blends.MissingBlend = true;
        Click(page, "View Summary");
        Assert.AreEqual(0, fixture.Blends.SummaryCalls);
        StringAssert.Contains(page.Markup, "blend is no longer available");
    }

    [TestMethod]
    public void SummaryRechecksCompanyAndSurfacesLoadFailures()
    {
        using var fixture = new Fixture();
        fixture.Blends.FailSummary = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "View Summary");
        StringAssert.Contains(page.Markup, "Summary unavailable");
        Assert.AreEqual(1, fixture.Blends.SummaryCalls);
        fixture.ChangeCompany();
        Click(page, "More"); Click(page, "View Summary");
        Assert.AreEqual(1, fixture.Blends.SummaryCalls);
        StringAssert.Contains(page.Markup, "working company changed");
    }

    [TestMethod]
    public void MoreMenuDownloadGeneratesExcelForWorkingCompany()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        Click(page, "Download");
        Assert.AreEqual((1, 2, true), fixture.Reports.Request);
        Assert.IsTrue(page.Markup.Contains("BLEND-1 sheet downloaded", StringComparison.Ordinal));
        Assert.AreEqual(0, page.FindAll("[role=menu]").Count);
    }

    private static void Click(IRenderedComponent<CreateBlend> page, string text) =>
        page.FindAll(text == "Search" ? "dialog button" : "button").Single(button => button.TextContent.Trim() == text)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()).GetAwaiter().GetResult();

    private sealed class Fixture : IDisposable
    {
        private readonly BlendIdentityDbContext database;
        public Bunit.TestContext Context { get; } = new();
        public FakeBlends Blends { get; } = new();
        public FakeReports Reports { get; } = new();

        public Fixture(bool admin = true, bool grantPrint = false)
        {
            var company = TestData.Company(2);
            database = new TestDatabaseFactory().CreateDbContext();
            database.Companies.Add(company);
            if (!admin)
            {
                database.Modules.Add(new BlendModule { Id = 1, CompanyId = company.Id, Name = "Blend" });
                database.UserCompanies.Add(new BlendUserCompany { UserId = "user-1", CompanyId = company.Id });
                database.Roles.Add(new BlendIdentityRole("role", "Role", company.Id) { Id = "role-1" });
                database.UserRoles.Add(new IdentityUserRole<string> { UserId = "user-1", RoleId = "role-1" });
                database.MenuItems.Add(new BlendMenuItem { Id = 1, CompanyId = company.Id, ModuleId = 1, Name = "Create Blend", Path = "/Operations/Blend" });
                database.MenuItemRoles.Add(new BlendMenuItemRole { MenuItemId = 1, RoleId = "role-1" });
                database.MenuItemOperations.Add(new BlendMenuItemOperation { Id = 1, MenuItemId = 1, Key = "print", Name = "Print" });
                if (grantPrint) database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 1 });
            }
            database.SaveChanges();
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule("./Components/Pages/CreateBlend.razor.js").Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule("./Components/Pages/BlendReports.razor.js").Mode = JSRuntimeMode.Loose;
            Context.Services.AddSingleton<IBlendSheetReportService>(Reports);
            Context.Services.AddSingleton(database);
            Context.Services.AddSingleton<IBlendCreationService>(Blends);
            Context.Services.AddSingleton<IContractService>(new FakeContracts());
            Context.Services.AddSingleton<IDocumentService>(new FakeDocuments());
            Context.Services.AddSingleton<AuthenticationStateProvider>(new FixedAuth(TestData.Principal(company.Id, admin, "role-1")));
        }

        public void RevokePrint() { database.RoleOperations.Remove(database.RoleOperations.Single()); database.SaveChanges(); }
        public void ChangeCompany() { database.Companies.Single().CompanyNumber = 3; database.SaveChanges(); }
        public void Dispose() { Context.Dispose(); database.Dispose(); }
    }

    private sealed class FakeReports : IBlendSheetReportService
    {
        public (int BlendId, int CompanyId, bool Excel)? Request { get; private set; }
        public byte[] Generate(int blendId, BlendReportKind kind, string? companyName, int companyId, string printedBy, string dateFormat, BlendReportOptions? options = null)
        {
            Request = (blendId, companyId, options?.Excel ?? false);
            return [1, 2, 3];
        }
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
        public BlendTraceSummary Summary { get; set; } = new(null, [], []);
        public int SummaryCalls { get; private set; }
        public bool FailSummary { get; set; }
        public bool MissingBlend { get; set; }
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => MissingBlend ? [] : [new() { Id = 1, BlendNo = "BLEND-1", Contract = 3, Standard = 4 }];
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
        public BlendTraceSummary GetBlendTraceSummary(long id) { SummaryCalls++; if (FailSummary) throw new InvalidOperationException("Summary unavailable"); return Summary; }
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
