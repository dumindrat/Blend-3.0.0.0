using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components.Pages;
using Blend.BusinessService;
using Blend.BusinessService.RejectLines;
using Blend.DataService.BlendCreation;
using Blend.DataService.RejectLines;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class LineRejectShortComponentTests
{
    [TestMethod]
    public void ListsLinesLikeLegacyAndSearchesByBoxNo()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        Assert.AreEqual(("all", 2), fixture.Lines.Calls[0]);
        var headers = page.FindAll(".operation-list-scroll table.line-table thead th[scope=col]").Select(h => h.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "BOX NO", "INVOICE", "LOT NO", "SALE DATE", "Details", "ACTIONS" }, headers);
        var item = page.Find(".line-table tbody tr");
        var cells = item.QuerySelectorAll(":scope > td");
        Assert.AreEqual("BOX1", cells[0].TextContent.Trim());
        Assert.IsNull(item.QuerySelector(".blend-list__no"));
        StringAssert.Contains(cells[1].TextContent, "INV");
        StringAssert.Contains(cells[2].TextContent, "12");
        Assert.AreEqual("12/01/2026", cells[3].TextContent.Trim());
        Assert.AreEqual(3, item.QuerySelectorAll(".line-table__actions button").Length);
        var trigger = item.QuerySelector(".line-list-info__trigger")!;
        Assert.AreEqual("line-info-1", trigger.GetAttribute("popovertarget"));
        var callout = item.QuerySelector("#line-info-1")!;
        Assert.AreEqual("auto", callout.GetAttribute("popover"));
        foreach (var expected in new[] { "BR", "12/01/2026", "SC", "ST", "BOPF", "STD", "GM", "10.00", "200.00", "20.00", "Last modified" })
            StringAssert.Contains(callout.TextContent, expected);
        var toolbar = page.Find(".panel-header .broker-toolbar");
        Assert.IsNotNull(toolbar.QuerySelector("#line-search.broker-search"));
        var clear = toolbar.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Clear");
        Assert.IsNotNull(clear.GetAttribute("disabled"));
        page.Find("#line-search").Input("A~1");
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Search").Click();
        page.WaitForAssertion(() => Assert.AreEqual(("A~1", 2), fixture.Lines.Calls[^1]));
        Assert.AreEqual("10", page.Find("#line-search").GetAttribute("maxlength"));
        page.FindAll(".broker-toolbar button").Single(button => button.TextContent.Trim() == "Clear").Click();
        page.WaitForAssertion(() => Assert.AreEqual(("all", 2), fixture.Lines.Calls[^1]));
        Assert.AreEqual("", page.Find("#line-search").GetAttribute("value"));
    }

    [TestMethod]
    public void RejectAndShortButtonsReflectSeparatePermissions()
    {
        using var fixture = new Fixture();
        fixture.Grant(2);
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        var reject = page.FindAll(".line-table tbody td button").Single(button => button.TextContent.Trim() == "Reject");
        var shortButton = page.FindAll(".line-table tbody td button").Single(button => button.TextContent.Trim() == "Short");
        StringAssert.Contains(reject.GetAttribute("title"), "does not have the Reject permission");
        Assert.IsNotNull(reject.GetAttribute("disabled"));
        Assert.IsNull(shortButton.GetAttribute("disabled"));
    }

    [TestMethod]
    public void RejectDrawerConfirmsThenSubmitsAndReloads()
    {
        using var fixture = new Fixture();
        fixture.Grant(1);
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table tbody td button").Single(b => b.TextContent.Trim() == "Reject").Click();
        Assert.IsNull(page.Find("#adjust-packs").GetAttribute("disabled"));
        Assert.IsNotNull(page.Find("#adjust-qty").GetAttribute("disabled"));
        page.Find("#adjust-packs").Input("2");
        StringAssert.Contains(page.Find("#adjust-qty").GetAttribute("value"), "40.00");
        page.Find("form").Submit();
        StringAssert.Contains(page.Markup, "A reason is required");
        page.Find("#adjust-reason").Input("Damaged");
        page.Find("form").Submit();
        StringAssert.Contains(page.Markup, "cannot be undone");
        Assert.AreEqual(0, fixture.Lines.Rejected.Count);
        page.FindAll(".modal-actions button").Single(b => b.TextContent.Contains("Confirm reject")).Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, fixture.Lines.Rejected.Count));
        var request = fixture.Lines.Rejected[0];
        Assert.AreEqual((2m, 40m, "Damaged"), (request.Packs, request.Qty, request.Reason));
        Assert.IsFalse(string.IsNullOrWhiteSpace(request.User));
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Rejected 2.00 packs"));
        Assert.AreEqual(2, fixture.Lines.Calls.Count);
    }

    [TestMethod]
    public void ShortDrawerDerivesPacksAndShowsFailures()
    {
        using var fixture = new Fixture();
        fixture.Grant(2);
        fixture.Lines.Result = BusinessOperationResult.Failure("The stock line changed.");
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table tbody td button").Single(b => b.TextContent.Trim() == "Short").Click();
        Assert.IsNotNull(page.Find("#adjust-packs").GetAttribute("disabled"));
        Assert.IsNull(page.Find("#adjust-qty").GetAttribute("disabled"));
        page.Find("#adjust-qty").Input("50");
        StringAssert.Contains(page.Find("#adjust-packs").GetAttribute("value"), "3.00");
        page.Find("#adjust-reason").Input("Short");
        page.Find("form").Submit();
        page.FindAll(".modal-actions button").Single(b => b.TextContent.Contains("Confirm short")).Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "The stock line changed."));
        Assert.AreEqual(50m, fixture.Lines.Shorted.Single().Qty);
    }

    [TestMethod]
    [DataRow(1, "Reject")]
    [DataRow(2, "Short")]
    public void DrawerShowsIdentifiersAndDisclosesRemainingDetails(int operation, string action)
    {
        using var fixture = new Fixture();
        fixture.Grant(operation);
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table tbody td button").Single(b => b.TextContent.Trim() == action).Click();

        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-adjust-chips > div").Count));
        var chip = page.Find(".line-adjust-chips > div");
        Assert.AreEqual("Box no", chip.QuerySelector("dt")!.TextContent.Trim());
        Assert.AreEqual("BOX1", chip.QuerySelector("dd")!.TextContent.Trim());
        var disclosure = page.Find(".line-adjust-drawer details.line-adjust-info");
        Assert.IsNull(disclosure.GetAttribute("open"));
        Assert.AreEqual("More line details", disclosure.QuerySelector("summary")!.GetAttribute("aria-label"));
        var detailRows = disclosure.QuerySelectorAll(".line-adjust-info__card dl > div");
        Assert.IsTrue(detailRows.Any(row => row.QuerySelector("dt")!.TextContent.Trim() == "Lot no" && row.QuerySelector("dd")!.TextContent.Trim() == "12"));
        Assert.IsTrue(detailRows.Any(row => row.QuerySelector("dt")!.TextContent.Trim() == "Invoice" && row.QuerySelector("dd")!.TextContent.Trim() == "INV"));
        var details = disclosure.QuerySelector(".line-adjust-info__card")!.TextContent;
        foreach (var expected in new[] { "BR", "BOPF", "GM", "Net", "20.00", "Packs", "10.00", "Qty", "200.00", "Reduced qty" })
            StringAssert.Contains(details, expected);
        fixture.DialogModule.VerifyInvoke("show");
        page.Find("button[aria-label='Close']").Click();
        fixture.DialogModule.VerifyInvoke("close");
    }

    [TestMethod]
    public void OptionsShowsCompanyScopedHistoryWithUngrantedActionsDisabled()
    {
        using var fixture = new Fixture();
        fixture.Lines.History = [new() { AdjustmentId = 7, Packs = 2, Qty = 40, AdjustmentType = "Reject", Reason = "Damaged", Status = "Default", User = "operator" }];
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => Assert.AreEqual((1, 2), fixture.Lines.HistoryCalls.Single()));
        StringAssert.Contains(page.Find("#line-adjust-title").TextContent, "Adjustment details");
        StringAssert.Contains(page.Find(".line-adjust-chips").TextContent, "BOX1");
        var table = page.Find(".line-adjust-history-table");
        CollectionAssert.AreEqual(new[] { "PACKS", "QTY", "TYPE", "REASON", "STATUS", "USER", "ACTIONS" }, table.QuerySelectorAll("th").Select(th => th.TextContent.Trim()).ToArray());
        foreach (var value in new[] { "2.00", "40.00", "Reject", "Damaged", "Default", "operator" }) StringAssert.Contains(table.TextContent, value);
        Assert.AreEqual(0, page.FindAll("dialog form").Count);
        Assert.IsTrue(page.FindAll(".line-adjust-history-table button").All(b => b.HasAttribute("disabled")));
        page.Find("dialog .modal-actions button").Click();
        fixture.DialogModule.VerifyInvoke("close");
    }

    [TestMethod]
    [DataRow(3, "Revert", "revert")]
    [DataRow(4, "Settle Payment", "settle")]
    public void OptionsRequiresSeparatePermissionAndConfirmation(int permission, string label, string action)
    {
        using var fixture = new Fixture();
        fixture.Grant(permission);
        fixture.Lines.History = [new() { AdjustmentId = 7, StatusId = 0, RowVersion = new byte[8], Packs = 2, Qty = 40 }];
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => Assert.AreEqual(2, page.FindAll(".line-adjust-history-table button").Count));
        var buttons = page.FindAll(".line-adjust-history-table button");
        Assert.IsFalse(buttons.Single(b => b.TextContent.Trim() == label).HasAttribute("disabled"));
        Assert.IsTrue(buttons.Single(b => b.TextContent.Trim() != label).HasAttribute("disabled"));
        buttons.Single(b => b.TextContent.Trim() == label).Click();
        Assert.AreEqual(0, fixture.Lines.HistoryWrites.Count);
        if (action == "revert")
        {
            page.FindAll(".line-history-confirm-actions button").Single(b => b.TextContent.Trim() == "Confirm").Click();
            StringAssert.Contains(page.Markup, "A reason is required");
            page.Find("#revert-reason").Input("Damaged");
        }
        page.FindAll(".line-history-confirm-actions button").Single(b => b.TextContent.Trim() == "Confirm").Click();
        page.WaitForAssertion(() => Assert.AreEqual(1, fixture.Lines.HistoryWrites.Count));
        var write = fixture.Lines.HistoryWrites.Single();
        Assert.AreEqual((action, 1, 7, action == "revert" ? "Damaged" : "", 2), write);
        page.WaitForAssertion(() => Assert.AreEqual(2, fixture.Lines.HistoryCalls.Count));
    }

    [TestMethod]
    public void OptionsRechecksPermissionBeforeSettlement()
    {
        using var fixture = new Fixture();
        fixture.Grant(4);
        fixture.Lines.History = [new() { AdjustmentId = 7, StatusId = 0, RowVersion = new byte[8] }];
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => Assert.AreEqual(2, page.FindAll(".line-adjust-history-table button").Count));
        page.FindAll(".line-adjust-history-table button").Single(b => b.TextContent.Trim() == "Settle Payment").Click();
        fixture.Revoke(4);
        page.FindAll(".line-history-confirm-actions button").Single(b => b.TextContent.Trim() == "Confirm").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "no longer has permission"));
        Assert.AreEqual(0, fixture.Lines.HistoryWrites.Count);
    }

    [TestMethod]
    public void OptionsDisablesActionsForProcessedAdjustments()
    {
        using var fixture = new Fixture();
        fixture.Grant(3); fixture.Grant(4);
        fixture.Lines.History = [new() { AdjustmentId = 7, StatusId = 3, RowVersion = new byte[8], Status = "Payment Settled" }];
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => Assert.AreEqual(2, page.FindAll(".line-adjust-history-table button").Count));
        Assert.IsTrue(page.FindAll(".line-adjust-history-table button").All(b => b.HasAttribute("disabled")));
    }

    [TestMethod]
    public void OptionsShowsEmptyHistoryAndRejectsChangedCompany()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "No adjustments found for this line."));
        page.Find("dialog .modal-actions button").Click();
        fixture.ChangeCompany();
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "working company changed"));
        Assert.AreEqual(1, fixture.Lines.HistoryCalls.Count);
    }

    [TestMethod]
    public void OptionsRechecksMenuAccess()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => Assert.AreEqual(1, page.FindAll(".line-table tbody tr").Count));
        fixture.RevokeMenu();
        page.FindAll(".line-table__buttons button").Single(b => b.TextContent.Trim() == "Options").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "no longer has access"));
        Assert.AreEqual(0, fixture.Lines.HistoryCalls.Count);
    }

    [TestMethod]
    public void RoleWithoutMenuAccessSeesNoLines()
    {
        using var fixture = new Fixture(assignMenu: false);
        var page = fixture.Context.RenderComponent<LineRejectShort>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "does not have access"));
        Assert.AreEqual(0, fixture.Lines.Calls.Count);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly BlendIdentityDbContext database;
        public Bunit.TestContext Context { get; } = new();
        public FakeLines Lines { get; } = new();
        public BunitJSModuleInterop DialogModule { get; }

        public Fixture(bool assignMenu = true)
        {
            var company = TestData.Company(2);
            database = new TestDatabaseFactory().CreateDbContext();
            database.Companies.Add(company);
            database.Modules.Add(new BlendModule { Id = 1, CompanyId = company.Id, Name = "Blend" });
            database.UserCompanies.Add(new BlendUserCompany { UserId = "user-1", CompanyId = company.Id });
            database.Roles.Add(new BlendIdentityRole("role", "Role", company.Id) { Id = "role-1" });
            database.UserRoles.Add(new IdentityUserRole<string> { UserId = "user-1", RoleId = "role-1" });
            database.MenuItems.Add(new BlendMenuItem { Id = 1, CompanyId = company.Id, ModuleId = 1, Name = "Line Reject & Short", Path = "/Operations/LineRejectShort" });
            if (assignMenu) database.MenuItemRoles.Add(new BlendMenuItemRole { MenuItemId = 1, RoleId = "role-1" });
            database.MenuItemOperations.AddRange(
                new BlendMenuItemOperation { Id = 1, MenuItemId = 1, Key = "reject", Name = "Reject" },
                new BlendMenuItemOperation { Id = 2, MenuItemId = 1, Key = "short", Name = "Short" },
                new BlendMenuItemOperation { Id = 3, MenuItemId = 1, Key = "revert", Name = "Revert" },
                new BlendMenuItemOperation { Id = 4, MenuItemId = 1, Key = "settle-payment", Name = "Settle Payment" });
            database.SaveChanges();
            Context.JSInterop.Mode = Bunit.JSRuntimeMode.Loose;
            DialogModule = Context.JSInterop.SetupModule("./Components/Pages/LineRejectShort.razor.js");
            DialogModule.Mode = Bunit.JSRuntimeMode.Loose;
            Context.Services.AddSingleton(database);
            Context.Services.AddSingleton<IRejectLineService>(Lines);
            Context.Services.AddSingleton<AuthenticationStateProvider>(new FixedAuth(TestData.Principal(company.Id, false, "role-1")));
        }

        public void Grant(int operationId) { database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = operationId }); database.SaveChanges(); }
        public void Revoke(int operationId) { database.RoleOperations.Remove(database.RoleOperations.Single(item => item.OperationId == operationId)); database.SaveChanges(); }
        public void ChangeCompany() { database.Companies.Single().CompanyNumber = 3; database.SaveChanges(); }
        public void RevokeMenu() { database.MenuItemRoles.Remove(database.MenuItemRoles.Single()); database.SaveChanges(); }
        public void Dispose() { Context.Dispose(); database.Dispose(); }
    }

    private sealed class FakeLines : IRejectLineService
    {
        public List<(string Search, int CompanyId)> Calls { get; } = [];
        public List<(int StockId, int CompanyId)> HistoryCalls { get; } = [];
        public IReadOnlyList<LineAdjustmentRecord> History { get; set; } = [];
        public List<(string Action, int StockId, int AdjustmentId, string Reason, int CompanyId)> HistoryWrites { get; } = [];
        public IReadOnlyList<LineAdjustmentRecord> GetAdjustments(int stockId, int companyId) { HistoryCalls.Add((stockId, companyId)); return History; }
        public BusinessOperationResult RequestRevert(int stockId, LineAdjustmentRecord adjustment, string reason, string user, int companyId) { HistoryWrites.Add(("revert", stockId, adjustment.AdjustmentId, reason, companyId)); return Result; }
        public BusinessOperationResult SettlePayment(int stockId, LineAdjustmentRecord adjustment, string user, int companyId) { HistoryWrites.Add(("settle", stockId, adjustment.AdjustmentId, "", companyId)); return Result; }

        public IReadOnlyList<StraightLineStockRecord> GetRejectableLines(string search, int companyId)
        {
            Calls.Add((search, companyId));
            return [new() { Id = 1, StockItemId = 2, BoxNo = "BOX1", BrokerCode = "BR", SaleDate = "12/01/2026", LotNo = "12", Invoice = "INV", SaleCode = "SC", SaleType = "ST", Grade = "BOPF", Standard = "STD", GardenMark = "GM", NetWeight = 20, Packs = 10, Qty = 200, ModifiedDate = "12/01/2026 10:00" }];
        }

        public RejectLineLimits GetLimits(StraightLineStockRecord line, decimal packs) => new(line.Packs, Math.Min(packs * line.NetWeight, line.Qty ?? 0));
        public decimal GetShortPacks(StraightLineStockRecord line, decimal qty) => Math.Min(Math.Ceiling(qty / line.NetWeight), line.Packs);
        public List<RejectLineRequest> Rejected { get; } = [];
        public List<ShortLineRequest> Shorted { get; } = [];
        public BusinessOperationResult Result { get; set; } = BusinessOperationResult.Success();
        public BusinessOperationResult RejectLine(RejectLineRequest request, int companyId) { Rejected.Add(request); return Result; }
        public BusinessOperationResult ShortLine(ShortLineRequest request, int companyId) { Shorted.Add(request); return Result; }
    }

    private sealed class FixedAuth(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }
}
