using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components.Pages;
using Blend.BlazorApp.Services;
using Blend.BusinessService;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Contracts;
using Blend.DataService.BlendCreation;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class BlendReportsComponentTests
{
    [TestMethod]
    public void BlendSheetOpensDrawerAndGeneratesPdfOrExcelWithSelectedValues()
    {
        using var fixture = new Fixture();
        fixture.GrantPrint();
        var page = fixture.Context.RenderComponent<BlendReports>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("tbody tr").Count));
        Assert.IsFalse(page.FindAll("button").Any(button => button.TextContent.Trim() == "Options"));
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Find("dialog").TextContent, "Blend Sheet options"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-form-drawer"));
        StringAssert.Contains(page.Find("dialog").TextContent, "BLEND-1");
        Assert.IsTrue(page.Find("dialog input[type=checkbox]").HasAttribute("checked"));
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, fixture.Reports.Calls.Count));
        Assert.AreEqual(new BlendReportOptions(true, false), fixture.Reports.Calls[0].Options);
        Assert.AreEqual((1, 2, BlendReportKind.BlendSheet), (fixture.Reports.Calls[0].Id, fixture.Reports.Calls[0].CompanyId, fixture.Reports.Calls[0].Kind));
        page.WaitForAssertion(() => Assert.IsTrue(fixture.ReportModule.Invocations.Any(call => call.Identifier == "showPdf")));
        page.Find("dialog input[type=checkbox]").Change(false);
        page.Find("#blend-report-output").Change("excel");
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => Assert.AreEqual(2, fixture.Reports.Calls.Count));
        Assert.AreEqual(new BlendReportOptions(false, true), fixture.Reports.Calls[1].Options);
        page.WaitForAssertion(() => Assert.IsTrue(fixture.ReportModule.Invocations.Any(call => call.Identifier == "downloadExcel")));
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Cancel").Click();
        Assert.AreEqual(0, page.FindAll("#blend-report-dialog-title").Count);
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => Assert.IsTrue(page.Find("dialog input[type=checkbox]").HasAttribute("checked")));
        page.InvokeAsync(() => page.Instance.CancelFromDialogAsync()).GetAwaiter().GetResult();
        Assert.AreEqual(0, page.FindAll("#blend-report-dialog-title").Count);
    }

    [TestMethod]
    [DataRow("pdf", true)]
    [DataRow("pdf", false)]
    [DataRow("excel", true)]
    [DataRow("excel", false)]
    public void DrawerPassesBothValueChoicesForEachFormat(string output, bool withValues)
    {
        using var fixture = new Fixture();
        fixture.GrantPrint();
        var page = fixture.Context.RenderComponent<BlendReports>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("tbody tr").Count));
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("#blend-report-output").Count));
        page.Find("dialog input[type=checkbox]").Change(withValues);
        page.Find("#blend-report-output").Change(output);
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => Assert.AreEqual(new BlendReportOptions(withValues, output == "excel"), fixture.Reports.Calls.Single().Options));
    }

    [TestMethod]
    public void DrawerReportsErrorsAndBlocksChangedCompany()
    {
        using var fixture = new Fixture();
        fixture.GrantPrint();
        var page = fixture.Context.RenderComponent<BlendReports>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("tbody tr").Count));
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("#blend-report-output").Count));
        fixture.Reports.Failure = new EmptyBlendReportException();
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "No report data"));
        fixture.ChangeCompanyMapping();
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "working company changed"));
        Assert.AreEqual(1, fixture.Reports.Calls.Count);
    }

    [TestMethod]
    public void ProductionAllowsExcelAndDisablesPdf()
    {
        using var fixture = new Fixture(development: false);
        fixture.GrantPrint();
        var page = fixture.Context.RenderComponent<BlendReports>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("tbody tr").Count));
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => Assert.IsNotNull(page.Find("#blend-report-output")));
        Assert.IsTrue(page.Find("#blend-report-output option[value=pdf]").HasAttribute("disabled"));
        Assert.IsFalse(page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").HasAttribute("disabled"));
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => Assert.AreEqual(new BlendReportOptions(true, true), fixture.Reports.Calls.Single().Options));
        Assert.IsTrue(page.FindAll("button").Single(button => button.TextContent.Trim() == "Canister Sheet").HasAttribute("disabled"));
    }

    [TestMethod]
    public void PrintPermissionIsRecheckedBeforeGenerating()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<BlendReports>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("tbody tr").Count));
        Assert.IsTrue(page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").HasAttribute("disabled"));
        fixture.GrantPrint();
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Search").Click();
        page.WaitForAssertion(() => Assert.IsFalse(page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").HasAttribute("disabled")));
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Blend Sheet").Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll("#blend-report-output").Count));
        fixture.RevokePrint();
        page.FindAll("dialog button").Single(button => button.TextContent.Trim() == "Generate report").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Find("dialog").TextContent, "no longer has the Blend Reports Print permission"));
        Assert.AreEqual(0, fixture.Reports.Calls.Count);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly BlendIdentityDbContext database;
        public Bunit.TestContext Context { get; } = new();
        public FakeReports Reports { get; } = new();
        public BunitJSModuleInterop ReportModule { get; }

        public Fixture(bool development = true)
        {
            var company = TestData.Company(2);
            database = new TestDatabaseFactory().CreateDbContext();
            database.Companies.Add(company);
            database.Modules.Add(new BlendModule { Id = 1, CompanyId = company.Id, Name = "Blend" });
            database.UserCompanies.Add(new BlendUserCompany { UserId = "user-1", CompanyId = company.Id });
            database.Roles.Add(new BlendIdentityRole("role", "Role", company.Id) { Id = "role-1" });
            database.UserRoles.Add(new IdentityUserRole<string> { UserId = "user-1", RoleId = "role-1" });
            database.MenuItems.Add(new BlendMenuItem { Id = 1, CompanyId = company.Id, ModuleId = 1, Name = "Blend Reports", Path = "/Reports/Blend" });
            database.MenuItemRoles.Add(new BlendMenuItemRole { MenuItemId = 1, RoleId = "role-1" });
            database.MenuItemOperations.Add(new BlendMenuItemOperation { Id = 1, MenuItemId = 1, Key = "print", Name = "Print" });
            database.SaveChanges();
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule("./Components/Pages/CreateBlend.razor.js").Mode = JSRuntimeMode.Loose;
            ReportModule = Context.JSInterop.SetupModule("./Components/Pages/BlendReports.razor.js");
            ReportModule.Mode = JSRuntimeMode.Loose;
            Context.Services.AddSingleton<IHostEnvironment>(new TestEnvironment { EnvironmentName = development ? Environments.Development : Environments.Production });
            Context.Services.AddSingleton(database);
            Context.Services.AddSingleton<IBlendCreationService>(new FakeBlends());
            Context.Services.AddSingleton<IContractService>(new FakeContracts());
            Context.Services.AddSingleton<IBlendSheetReportService>(Reports);
            Context.Services.AddSingleton<AuthenticationStateProvider>(new FixedAuth(TestData.Principal(company.Id, false, "role-1")));
        }
        public void GrantPrint() { database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 1 }); database.SaveChanges(); }
        public void RevokePrint() { database.RoleOperations.Remove(database.RoleOperations.Single()); database.SaveChanges(); }
        public void ChangeCompanyMapping() { database.Companies.Single().CompanyNumber = 3; database.SaveChanges(); }
        public void Dispose() { Context.Dispose(); database.Dispose(); }
    }

    private sealed class FakeReports : IBlendSheetReportService
    {
        public List<(int Id, int CompanyId, BlendReportKind Kind, BlendReportOptions? Options)> Calls { get; } = [];
        public Exception? Failure { get; set; }
        public byte[] Generate(int blendId, BlendReportKind kind, string? companyName, int companyId, string printedBy, string dateFormat, BlendReportOptions? options = null)
        {
            Calls.Add((blendId, companyId, kind, options));
            if (Failure is not null) throw Failure;
            return [37, 80, 68, 70];
        }
    }

    private sealed class FixedAuth(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }
    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class FakeBlends : IBlendCreationService
    {
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => [new() { Id = 1, BlendNo = "BLEND-1" }];
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendDetails GetBlendById(long id) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public BlendTraceSummary GetBlendTraceSummary(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy) => throw new NotSupportedException();
        public StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) => throw new NotSupportedException();
        public IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems() => throw new NotSupportedException();
        public string CreateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void UpdateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void DeleteBlend(long blendId) => throw new NotSupportedException();
        public void AddItem(BlendItemRecord item) => throw new NotSupportedException();
        public void RemoveItem(BlendItemRecord item) => throw new NotSupportedException();
        public void EnableTeaBoard(long blendId, string user) => throw new NotSupportedException();
        public void DisableTeaBoard(long blendId, string user) => throw new NotSupportedException();
    }
    private sealed class FakeContracts : IContractService
    {
        public IReadOnlyList<BuyerContract> GetContractList(string searchText, int companyId) => [];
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
