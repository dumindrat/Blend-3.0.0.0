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
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class CreateBlendStockComponentTests
{
    [TestMethod]
    public void ListIsACompactTableWithDetailsInAPopup()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        var headers = page.FindAll(".operation-list-scroll table.blend-table thead th[scope=col]").Select(h => h.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "BLEND NO", "CONTRACT", "STANDARD", "STATUS", "Details", "ACTIONS" }, headers);
        var row = page.Find(".blend-table tbody tr");
        var cells = row.QuerySelectorAll(":scope > td");
        Assert.AreEqual(6, cells.Length);
        Assert.IsFalse(string.IsNullOrWhiteSpace(cells[0].TextContent));
        Assert.IsNotNull(cells[5].QuerySelector(".blend-table__buttons"));
        var buttons = cells[5].QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ToArray();
        foreach (var expected in new[] { "Edit", "Lines", "Delete", "\u22ee" }) CollectionAssert.Contains(buttons, expected);
        var more = row.QuerySelector(".blend-more__toggle")!;
        Assert.AreEqual("More actions for blend BLEND-1", more.GetAttribute("aria-label"));
        Assert.AreEqual("true", more.QuerySelector("span")!.GetAttribute("aria-hidden"));
        var trigger = row.QuerySelector(".line-list-info__trigger")!;
        var card = row.QuerySelector("#" + trigger.GetAttribute("popovertarget"))!;
        Assert.AreEqual("auto", card.GetAttribute("popover"));
        var labels = card.QuerySelectorAll("dt").Select(d => d.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "Export qty", "Line qty", "Completion date", "Last modified", "Modified by" }, labels);
        Assert.IsFalse(cells.Take(5).Any(c => c.QuerySelector(".line-adjust-info__card") is null && c.TextContent.Contains("Last modified")));
    }

    [TestMethod]
    [DataRow(false, "Trial")]
    [DataRow(true, "Production")]
    public void ListShowsBlendModeInBadgeBesideStatus(bool production, string expectedMode)
    {
        using var fixture = new Fixture();
        fixture.Blends.ExportReady = production;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        var status = page.Find(".blend-table tbody td.blend-table__status");
        Assert.AreEqual("Open", status.QuerySelector("span:not(.blend-table__mode)")!.TextContent.Trim());
        Assert.AreEqual(expectedMode, status.QuerySelector(".blend-table__mode")!.TextContent.Trim());
    }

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
        var summary = page.Find("dialog .modal-heading .blend-detail-chips[aria-label='Blend details']");
        Assert.AreEqual(5, summary.QuerySelectorAll("dt").Length);
        StringAssert.Contains(summary.TextContent, "BLEND-1");
        StringAssert.Contains(summary.TextContent, "5.00");
        StringAssert.Contains(summary.QuerySelector(".blend-lines-status")!.TextContent, "Trial");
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
    [DataRow(false)]
    [DataRow(true)]
    public void StraightLineDetailsAppearInHeaderAndAllocationRemainsUsable(bool repeated)
    {
        using var fixture = new Fixture();
        fixture.Blends.IncludeRepeatedStock = repeated;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines");
        Click(page, "Add lines");
        Click(page, "Add");

        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-editor-drawer"));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-straight-drawer"));
        Assert.AreEqual("Add straight line", page.Find("#blend-dialog-title").TextContent.Trim());
        Assert.AreEqual(2, page.FindAll(".blend-straight-allocation col.allocation-input").Count);
        Assert.AreEqual("Line allocation", page.Find(".blend-straight-card #straight-allocation-heading").TextContent.Trim());
        Assert.IsNotNull(page.Find(".blend-straight-mode #add-mode"));
        Assert.IsNotNull(page.Find(".blend-straight-card .blend-straight-total"));
        var details = page.Find("dialog .modal-heading .blend-detail-chips[aria-label='Stock details']");
        Assert.AreEqual(repeated ? 4 : 3, details.QuerySelectorAll("dt").Length);
        StringAssert.Contains(details.TextContent, "BOX-ALL");
        StringAssert.Contains(details.TextContent, "BLEND-1");
        StringAssert.Contains(details.TextContent, "1.00 kg (1.00 packs)");
        Assert.AreEqual(repeated, details.TextContent.Contains("Repeated available", StringComparison.Ordinal));
        if (repeated) StringAssert.Contains(details.TextContent, "6.00 kg (2.00 packs)");
        Assert.AreEqual(repeated, page.FindAll("#add-packs2").Count == 1);
        Assert.IsTrue(page.Find("#add-qty1").HasAttribute("disabled"));
        page.Find("#add-mode").Change("qty");
        Assert.IsFalse(page.Find("#add-qty1").HasAttribute("disabled"));
        Assert.IsTrue(page.Find("#add-packs1").HasAttribute("disabled"));
        Assert.AreEqual("add-qty1", fixture.DownloadModule.Invocations.Last(call => call.Identifier == "focusStraightAllocation").Arguments[1]);
        page.Find("#add-mode").Change("packs");
        Assert.AreEqual("add-packs1", fixture.DownloadModule.Invocations.Last(call => call.Identifier == "focusStraightAllocation").Arguments[1]);
        Click(page, "Cancel");
        Assert.IsFalse(page.Find("dialog").ClassList.Contains("blend-straight-drawer"));
        Assert.AreEqual("Add lines", page.Find("#blend-dialog-title").TextContent.Trim());
    }

    [TestMethod]
    public void RepeatedLineCalculatesQuantitiesAndAddsBothLines()
    {
        using var fixture = new Fixture();
        fixture.Blends.IncludeRepeatedStock = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines"); Click(page, "Add lines"); Click(page, "Add");
        var grid = page.Find("[aria-label='Straight line allocation']");
        CollectionAssert.AreEqual(new[] { "First", "Repeated" }, grid.QuerySelectorAll("tbody th").Select(th => th.TextContent.Trim()).ToArray());
        StringAssert.Contains(grid.TextContent, "Reduced");
        StringAssert.Contains(grid.TextContent, "0.50");
        page.Find("#add-packs2").Change("1");
        Assert.AreEqual("3.00", page.Find("#add-qty2").GetAttribute("value"));
        StringAssert.Contains(page.Find("dialog").TextContent, "Total qty to add: 4.00");
        page.Find("#add-mode").Change("qty");
        Assert.AreEqual("3", page.Find("#add-qty2").GetAttribute("value"));
        page.Find("#add-qty2").Change("4");
        Assert.AreEqual("2.00", page.Find("#add-packs2").GetAttribute("value"));
        page.Find("#add-qty2").Change("7");
        Click(page, "Add to blend");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "Quantity exceeds");
        Assert.IsEmpty(fixture.Blends.AddedItems);
        page.Find("#add-qty2").Change("4");
        Click(page, "Add to blend");
        Assert.HasCount(2, fixture.Blends.AddedItems);
        Assert.AreEqual((1L, 1m, 1m), (fixture.Blends.AddedItems[0].StockId, fixture.Blends.AddedItems[0].Packs, fixture.Blends.AddedItems[0].BlendQty));
        Assert.AreEqual((2L, 2m, 4m), (fixture.Blends.AddedItems[1].StockId, fixture.Blends.AddedItems[1].Packs, fixture.Blends.AddedItems[1].BlendQty));
        Assert.AreEqual("Blend lines", page.Find("#blend-dialog-title").TextContent.Trim());
    }

    [TestMethod]
    public void RepeatedLineCanBeAddedAloneAndExcessIsRejected()
    {
        using var fixture = new Fixture();
        fixture.Blends.IncludeRepeatedStock = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines"); Click(page, "Add lines"); Click(page, "Add");
        page.Find("#add-packs1").Change("0");
        page.Find("#add-packs2").Change("3");
        Click(page, "Add to blend");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "Packs exceed");
        Assert.IsEmpty(fixture.Blends.AddedItems);
        page.Find("#add-packs2").Change("1");
        Click(page, "Add to blend");
        Assert.HasCount(1, fixture.Blends.AddedItems);
        Assert.AreEqual((2L, 1m, 3m), (fixture.Blends.AddedItems[0].StockId, fixture.Blends.AddedItems[0].Packs, fixture.Blends.AddedItems[0].BlendQty));
    }

    [TestMethod]
    public void RepeatedStockWithoutFirstLineCanBeAllocated()
    {
        using var fixture = new Fixture();
        fixture.Blends.IncludeRepeatedStock = true;
        fixture.Blends.FirstStockMissing = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "Lines"); Click(page, "Add lines"); Click(page, "Add");
        Assert.IsEmpty(page.FindAll("#add-packs1"));
        Assert.AreEqual("Repeated", page.Find(".blend-straight-allocation tbody th").TextContent.Trim());
        page.Find("#add-packs2").Change("1");
        page.Find("#add-mode").Change("qty");
        Assert.AreEqual("3", page.Find("#add-qty2").GetAttribute("value"));
        Assert.AreEqual("add-qty2", fixture.DownloadModule.Invocations.Last(call => call.Identifier == "focusStraightAllocation").Arguments[1]);
        page.Find("#add-qty2").Change("4");
        page.Find("#add-mode").Change("packs");
        Assert.AreEqual("2", page.Find("#add-packs2").GetAttribute("value"));
        Assert.AreEqual("add-packs2", fixture.DownloadModule.Invocations.Last(call => call.Identifier == "focusStraightAllocation").Arguments[1]);
        Click(page, "Add to blend");
        Assert.HasCount(1, fixture.Blends.AddedItems);
        Assert.AreEqual((2L, 2m, 6m), (fixture.Blends.AddedItems[0].StockId, fixture.Blends.AddedItems[0].Packs, fixture.Blends.AddedItems[0].BlendQty));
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
    public void MorePopupListsOperationsAndClosesOnDismissal()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Assert.AreEqual(0, page.FindAll(".blend-more__popup").Count);
        Click(page, "More");
        Assert.AreEqual("dialog", page.Find(".blend-more__toggle").GetAttribute("aria-haspopup"));
        Assert.AreEqual("true", page.Find(".blend-more__toggle").GetAttribute("aria-expanded"));
        Assert.AreEqual("auto", page.Find(".blend-more__popup").GetAttribute("popover"));
        Assert.IsTrue(fixture.DownloadModule.Invocations.Any(call => call.Identifier == "showMorePopup"));
        var items = page.FindAll(".blend-more__item").Select(i => i.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "Production enable", "Download", "View Summary", "Stores Instruction" }, items);
        Assert.IsFalse(page.FindAll(".blend-more__item").Last().HasAttribute("disabled"));
        page.InvokeAsync(() => page.Instance.MorePopupClosedAsync(1)).GetAwaiter().GetResult();
        Assert.AreEqual(0, page.FindAll(".blend-more__popup").Count);
        Assert.AreEqual("false", page.Find(".blend-more__toggle").GetAttribute("aria-expanded"));
        Click(page, "More");
        page.InvokeAsync(() => page.Instance.MorePopupClosedAsync(1)).GetAwaiter().GetResult();
        Assert.AreEqual(1, page.FindAll(".blend-more__popup").Count);
        page.Find(".blend-more__close").Click();
        Assert.AreEqual(0, page.FindAll(".blend-more__popup").Count);
    }

    [TestMethod]
    public void MoreMenuProductionEnableOpensConfirmationAndViewSummaryOpensDrawer()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        Click(page, "Production enable");
        Assert.AreEqual(0, page.FindAll(".blend-more__popup").Count);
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
        Assert.IsFalse(page.FindAll(".blend-more__item").Single(button => button.TextContent.Trim() == "View Summary").HasAttribute("disabled"));
        fixture.RevokePrint();
        Click(page, "View Summary");
        Assert.AreEqual(0, fixture.Blends.SummaryCalls);
        StringAssert.Contains(page.Markup, "no longer has the Create Blend Print permission");
        Click(page, "More");
        Assert.IsTrue(page.FindAll(".blend-more__item").Single(button => button.TextContent.Trim() == "View Summary").HasAttribute("disabled"));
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
    public void MoreMenuDownloadOpensLegacyThreeFileOptionsAndDownloadsAllFormats()
    {
        using var fixture = new Fixture();
        fixture.Blends.ExportReady = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        Click(page, "Download");
        Assert.AreEqual("Download options - BLEND-1", page.Find("#blend-dialog-title").TextContent.Trim());
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-download-drawer"));
        CollectionAssert.AreEqual(new[] { "Straight lines & blend balances", "Straight lines", "Blend balances" },
            page.FindAll(".blend-download-option__copy h3").Select(item => item.TextContent.Trim()).ToArray());

        ClickDownload(page, "Download Excel");
        AssertDownload(fixture.DownloadModule.Invocations.Last(call => call.Identifier == "downloadFile"), "BLEND-1.xlsx");
        ClickDownload(page, "Download Straight Lines");
        AssertDownload(fixture.DownloadModule.Invocations.Last(call => call.Identifier == "downloadFile"), "BLEND-1-SL.txt");
        ClickDownload(page, "Download Blend Balances");
        AssertDownload(fixture.DownloadModule.Invocations.Last(call => call.Identifier == "downloadFile"), "BLEND-1-BL.txt");
        Assert.IsTrue(page.Markup.Contains("BLEND-1-BL.txt downloaded", StringComparison.Ordinal));
        Assert.IsTrue(page.Find("dialog").ClassList.Contains("blend-download-drawer"));
    }

    [TestMethod]
    public void DownloadRequiresPrintPermissionAndLegacyProductionPrerequisites()
    {
        using var fixture = new Fixture(admin: false, grantReportPrint: true);
        fixture.Blends.ExportReady = true;
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More");
        var download = page.FindAll(".blend-more__item").Single(button => button.TextContent.Trim() == "Download");
        Assert.IsFalse(download.HasAttribute("disabled"));
        fixture.RevokeReportPrint();
        Click(page, "Download");
        Assert.AreEqual(0, fixture.Blends.ExportCalls);
        StringAssert.Contains(page.Markup, "no longer has the Blend Reports Print permission");
        Click(page, "More");
        Assert.IsTrue(page.FindAll(".blend-more__item").Single(button => button.TextContent.Trim() == "Download").HasAttribute("disabled"));

        using var notReady = new Fixture();
        var notReadyPage = notReady.Context.RenderComponent<CreateBlend>();
        Click(notReadyPage, "More");
        Assert.IsTrue(notReadyPage.FindAll(".blend-more__item").Single(button => button.TextContent.Trim() == "Download").HasAttribute("disabled"));
    }

    [TestMethod]
    public void StoresInstructionsAddConfirmRemoveAndPrint()
    {
        using var fixture = new Fixture();
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "Stores Instruction");
        Assert.AreEqual("Stores Instructions - BLEND-1", page.Find("#blend-dialog-title").TextContent.Trim());
        StringAssert.Contains(page.Markup, "No instructions have been added.");
        Click(page, "Add instruction");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "Enter an instruction");
        page.Find("#stores-instruction").Input("  Keep dry  ");
        Click(page, "Add instruction");
        Assert.AreEqual("Keep dry", fixture.Stores.Items.Single().Instruction);
        Assert.AreEqual((1, 2), fixture.Stores.LastScope);
        page.Find("#stores-instruction").Input("Pending text");
        Click(page, "Remove");
        Assert.HasCount(1, fixture.Stores.Items);
        Click(page, "Cancel");
        Click(page, "Print");
        Assert.IsTrue(fixture.ReportModule.Invocations.Any(call => call.Identifier == "showPdf"));
        Click(page, "Remove"); Click(page, "Confirm remove");
        Assert.HasCount(0, fixture.Stores.Items);
        Click(page, "Add instruction");
        Assert.AreEqual("Pending text", fixture.Stores.Items.Single().Instruction);
    }

    [TestMethod]
    public void StoresRequiresPrintAndRechecksCompanyAndPermissions()
    {
        using var fixture = new Fixture(admin: false, grantPrint: true);
        fixture.Stores.Items.Add(new() { Id = 1, BlendId = 1, Instruction = "Existing" });
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "Stores Instruction");
        Assert.IsTrue(page.FindAll("button").Single(b => b.TextContent.Trim() == "Add instruction").HasAttribute("disabled"));
        Assert.IsTrue(page.FindAll("button").Single(b => b.TextContent.Trim() == "Remove").HasAttribute("disabled"));
        fixture.RevokePrint();
        Click(page, "Print");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "Print permission");
        Assert.AreEqual(1, fixture.Stores.ReadCalls);
        using var changed = new Fixture();
        var changedPage = changed.Context.RenderComponent<CreateBlend>();
        Click(changedPage, "More"); changed.ChangeCompany(); Click(changedPage, "Stores Instruction");
        StringAssert.Contains(changedPage.Markup, "working company changed");
        Assert.AreEqual(0, changed.Stores.ReadCalls);
    }

    [TestMethod]
    public void StoresMutationsRecheckPermissionsAndDisplayErrors()
    {
        using var fixture = new Fixture(admin: false, grantPrint: true, grantStoresEdit: true);
        fixture.Stores.Items.Add(new() { Id = 1, BlendId = 1, Instruction = "Existing" });
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "Stores Instruction");
        page.Find("#stores-instruction").Input("New instruction");
        fixture.RevokeOperation(3);
        Click(page, "Add instruction");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "not permitted");
        Assert.HasCount(1, fixture.Stores.Items);
        Click(page, "Remove"); fixture.RevokeOperation(4); Click(page, "Confirm remove");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "not permitted");
        Assert.HasCount(1, fixture.Stores.Items);

        using var failed = new Fixture();
        var failedPage = failed.Context.RenderComponent<CreateBlend>();
        Click(failedPage, "More"); Click(failedPage, "Stores Instruction");
        failed.Stores.Fail = true;
        failedPage.Find("#stores-instruction").Input("Keep me"); Click(failedPage, "Add instruction");
        StringAssert.Contains(failedPage.Find("dialog [role=alert]").TextContent, "Stores unavailable");
        failed.Stores.Fail = false; Click(failedPage, "Add instruction");
        Assert.AreEqual("Keep me", failed.Stores.Items.Single().Instruction);
    }

    [TestMethod]
    public void StoresUsesBrowserPrintInProductionAndRechecksEmptyData()
    {
        using var fixture = new Fixture(development: false);
        fixture.Stores.Items.Add(new() { Id = 1, BlendId = 1, Instruction = "Handle carefully" });
        var page = fixture.Context.RenderComponent<CreateBlend>();
        Click(page, "More"); Click(page, "Stores Instruction");
        StringAssert.Contains(page.Find("dialog").TextContent, "browser's print dialog");
        Click(page, "Print");
        var invocation = fixture.DownloadModule.Invocations.Single(call => call.Identifier == "printStoresInstructions");
        Assert.AreEqual("BLEND-1", invocation.Arguments[1]);
        CollectionAssert.AreEqual(new[] { "Handle carefully" }, (string[])invocation.Arguments[2]!);
        fixture.Stores.Items.Clear(); Click(page, "Print");
        StringAssert.Contains(page.Find("dialog [role=alert]").TextContent, "Add an instruction before printing");
        Assert.AreEqual(1, fixture.DownloadModule.Invocations.Count(call => call.Identifier == "printStoresInstructions"));
    }

    [TestMethod]
    public void StoresPdfIncludesAllDataAndRejectsEmptyOrProduction()
    {
        var renderer = new StoresInstructionPdfService(new TestEnvironment());
        using var document = PdfDocument.Open(renderer.Generate("Company X", "BL-1", [new() { Instruction = "Keep dry" }, new() { Instruction = "Handle carefully" }]));
        var text = string.Join(" ", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
        foreach (var value in new[] { "Company X", "BL-1", "Keep dry", "Handle carefully" }) StringAssert.Contains(text, value);
        Assert.ThrowsExactly<InvalidOperationException>(() => renderer.Generate("Company", "BL-1", []));
        Assert.ThrowsExactly<InvalidOperationException>(() => new StoresInstructionPdfService(new TestEnvironment { EnvironmentName = Environments.Production }).Generate("Company", "BL-1", [new() { Instruction = "Test" }]));
    }

    private static void ClickDownload(IRenderedComponent<CreateBlend> page, string ariaLabel) =>
        page.Find($"button[aria-label='{ariaLabel}']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()).GetAwaiter().GetResult();

    private static void AssertDownload(Bunit.JSRuntimeInvocation invocation, string expectedName)
    {
        Assert.AreEqual("downloadFile", invocation.Identifier);
        Assert.AreEqual(expectedName, invocation.Arguments[0]);
        Assert.IsInstanceOfType<byte[]>(invocation.Arguments[2]);
        Assert.IsTrue(((byte[])invocation.Arguments[2]!).Length > 0);
    }

    private static void Click(IRenderedComponent<CreateBlend> page, string text) =>
        page.FindAll(text == "Search" ? "dialog button" : "button")
            .Single(button => text == "More" ? button.ClassList.Contains("blend-more__toggle") : button.TextContent.Trim() == text)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()).GetAwaiter().GetResult();

    private sealed class Fixture : IDisposable
    {
        private readonly BlendIdentityDbContext database;
        public Bunit.TestContext Context { get; } = new();
        public FakeBlends Blends { get; } = new();
        public FakeStores Stores { get; } = new();
        public BunitJSModuleInterop DownloadModule { get; }
        public BunitJSModuleInterop ReportModule { get; }

        public Fixture(bool admin = true, bool grantPrint = false, bool grantReportPrint = false, bool grantStoresEdit = false, bool development = true)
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
                database.MenuItems.AddRange(
                    new BlendMenuItem { Id = 1, CompanyId = company.Id, ModuleId = 1, Name = "Create Blend", Path = "/Operations/Blend" },
                    new BlendMenuItem { Id = 2, CompanyId = company.Id, ModuleId = 1, Name = "Blend Reports", Path = "/Reports/Blend" });
                database.MenuItemRoles.AddRange(new BlendMenuItemRole { MenuItemId = 1, RoleId = "role-1" }, new BlendMenuItemRole { MenuItemId = 2, RoleId = "role-1" });
                database.MenuItemOperations.AddRange(
                    new BlendMenuItemOperation { Id = 1, MenuItemId = 1, Key = "print", Name = "Print" },
                    new BlendMenuItemOperation { Id = 2, MenuItemId = 2, Key = "print", Name = "Print" },
                    new BlendMenuItemOperation { Id = 3, MenuItemId = 1, Key = "create", Name = "Create" },
                    new BlendMenuItemOperation { Id = 4, MenuItemId = 1, Key = "edit", Name = "Edit" });
                if (grantPrint) database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 1 });
                if (grantReportPrint) database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 2 });
                if (grantStoresEdit) { database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 3 }); database.RoleOperations.Add(new BlendRoleOperation { RoleId = "role-1", OperationId = 4 }); }
            }
            database.SaveChanges();
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            DownloadModule = Context.JSInterop.SetupModule("./Components/Pages/CreateBlend.razor.js");
            DownloadModule.Mode = JSRuntimeMode.Loose;
            ReportModule = Context.JSInterop.SetupModule("./js/pdf-report-viewer.js");
            ReportModule.Mode = JSRuntimeMode.Loose;
            var environment = new TestEnvironment { EnvironmentName = development ? Environments.Development : Environments.Production };
            Context.Services.AddSingleton<IHostEnvironment>(environment);
            Context.Services.AddSingleton(new StoresInstructionPdfService(environment));
            Context.Services.AddSingleton<IStoresInstructionService>(new StoresInstructionService(Stores));
            Context.Services.AddSingleton<IBlendExportDownloadService>(new BlendExportDownloadService(Blends));
            Context.Services.AddSingleton(database);
            Context.Services.AddSingleton<IBlendCreationService>(Blends);
            Context.Services.AddSingleton<IContractService>(new FakeContracts());
            Context.Services.AddSingleton<IDocumentService>(new FakeDocuments());
            Context.Services.AddSingleton<AuthenticationStateProvider>(new FixedAuth(TestData.Principal(company.Id, admin, "role-1")));
        }

        public void RevokePrint() { database.RoleOperations.Remove(database.RoleOperations.Single(item => item.OperationId == 1)); database.SaveChanges(); }
        public void RevokeReportPrint() { database.RoleOperations.Remove(database.RoleOperations.Single(item => item.OperationId == 2)); database.SaveChanges(); }
        public void RevokeOperation(int id) { database.RoleOperations.Remove(database.RoleOperations.Single(item => item.OperationId == id)); database.SaveChanges(); }
        public void ChangeCompany() { database.Companies.Single().CompanyNumber = 3; database.SaveChanges(); }
        public void Dispose() { Context.Dispose(); database.Dispose(); }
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

    private sealed class FakeStores : IStoresInstructionDataService
    {
        public List<StoresInstructionRecord> Items { get; } = [];
        public (int, int) LastScope { get; private set; }
        public int ReadCalls { get; private set; }
        public bool Fail { get; set; }
        public IReadOnlyList<StoresInstructionRecord> Get(int blendId, int companyId) { ReadCalls++; LastScope = (blendId, companyId); return Items.ToArray(); }
        public IReadOnlyList<StoresInstructionRecord> Add(int blendId, int companyId, string instruction) { if (Fail) throw new InvalidOperationException("Stores unavailable"); LastScope = (blendId, companyId); Items.Add(new() { Id = Items.Count + 1, BlendId = blendId, Instruction = instruction }); return Items.ToArray(); }
        public IReadOnlyList<StoresInstructionRecord> Remove(int blendId, int companyId, int instructionId) { LastScope = (blendId, companyId); Items.RemoveAll(item => item.Id == instructionId && item.BlendId == blendId); return Items.ToArray(); }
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
        public bool ExportReady { get; set; }
        public bool IncludeRepeatedStock { get; set; }
        public bool FirstStockMissing { get; set; }
        public List<BlendItemRecord> AddedItems { get; } = [];
        public int ExportCalls { get; private set; }
        public IReadOnlyList<BlendRecord> GetBlendList(string search, int companyId) => MissingBlend ? [] : [new() { Id = 1, BlendNo = "BLEND-1", Contract = 3, Standard = 4, LineQty = ExportReady ? 10 : 0, IsTeaBoardEnabled = ExportReady, CloseStatus = "Open" }];
        public BlendDetails GetBlendById(long id) => new(Details, Details.Sum(item => item.Qty), 0);
        public IReadOnlyList<StraightLineStockRecord> GetStraightLineStock(string search, int companyId, string? searchBy)
        {
            Requests.Add((search, companyId, searchBy));
            if (Fail) throw new InvalidOperationException("Stock unavailable");
            return [new() { Id = 1, BoxNo = search == "all" ? "BOX-ALL" : "BOX-FILTERED", Packs = 1, Qty = 1, NetWeight = 1 }];
        }
        public StraightLineStockGroup? GetStraightLineStockByBoxNo(string boxNo) => new(FirstStockMissing ? null : new() { Id = 1, StockItemId = 11, BoxNo = boxNo, Packs = 1, Qty = 1, NetWeight = 1 }, IncludeRepeatedStock ? new() { Id = 2, StockItemId = 12, BoxNo = boxNo, Packs = 2, Qty = 6, NetWeight = 3, ReducedQty = 0.5m } : null);
        public IReadOnlyList<BlendRecord> GetBlendListByContractAndStandard(int contractId, int standardId) => throw new NotSupportedException();
        public BlendHeaderRecord? GetBlendInfoById(long id) => throw new NotSupportedException();
        public BlendTraceSummary GetBlendTraceSummary(long id) { SummaryCalls++; if (FailSummary) throw new InvalidOperationException("Summary unavailable"); return Summary; }
        public IReadOnlyList<BlendExportStraightLineRecord> GetBlendExportStraightLines(long id) { ExportCalls++; return [new() { SaleDate = "01/12/2026", SaleCode = "5", BrokerCode = "BR", Qty = "10", Value = "20" }]; }
        public IReadOnlyList<BlendExportBalanceRecord> GetBlendExportBalances(long id) { ExportCalls++; return [new() { ClosedDate = "02/12/2026", BlendNo = "BB-1", BB = "2", BG = "1", ClosedRate = "3" }]; }
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsById(long id, string itemType) => throw new NotSupportedException();
        public IReadOnlyList<BlendAllocationRecord> GetBlendAllocationsByBoxNo(string boxNo) => throw new NotSupportedException();
        public IReadOnlyList<BlendStockRecord> GetBlendStock(string search, int companyId) { BalanceRequest = (search, companyId); return [new() { Id = 2, ItemName = "BALANCE-1" }]; }
        public IReadOnlyList<BlendQuickSearchRecord> GetBlendQuickSearchItems() => throw new NotSupportedException();
        public string CreateBlend(BlendRecord blend) { Created = blend; return blend.BlendNo!; }
        public void UpdateBlend(BlendRecord blend) => throw new NotSupportedException();
        public void DeleteBlend(long blendId) => throw new NotSupportedException();
        public void AddItem(BlendItemRecord item) => AddedItems.Add(item);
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
