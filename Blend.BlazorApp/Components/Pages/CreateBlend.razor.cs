using System.Globalization;
using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Services;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Contracts;
using Blend.DataService.BlendCreation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;

namespace Blend.BlazorApp.Components.Pages;

public partial class CreateBlend
{
    private const string PagePath = "/Operations/Blend";
    private const string ReportsPath = "/Reports/Blend";
    private IReadOnlyList<BlendRecord> BlendItems = [];
    private IReadOnlyList<BuyerContract> ContractItems = [];
    private IReadOnlyList<BuyerContractDetail> StandardItems = [];
    private IReadOnlyList<BlendNoByCon> ExistingBlends = [];
    private IReadOnlyList<StraightLineStockRecord> StraightStock = [];
    private IReadOnlyList<BlendStockRecord> BalanceStock = [];
    private BlendRecord? Selected;
    private BlendDetails? Details;
    private BlendTraceSummary? TraceSummary;
    private IReadOnlyList<StoresInstructionRecord> InstructionItems = [];
    private StoresInstructionRecord? InstructionTarget;
    private string InstructionText = "";
    private BlendDetailRecord? RemoveTarget;
    private StraightLineStockGroup? StraightGroup;
    private BlendStockRecord? BalanceTarget;
    private BlendInput Form = new();
    private Guid? CompanyId;
    private int? MappingId;
    private string? CompanyName, Error, PageError, Success, ManualBlendNo;
    private string Search = "", AppliedSearch = "all", DateFormat = CompanyDateFormats.MonthFirst;
    private string StockMode = "StraightLine", SearchBy = "BoxNo", StockSearch = "";
    private bool Loading = true, Busy, Closing, CanView, CanCreate, CanEdit, CanDelete, CanPrint, CanViewSummary, OpenAfterRender, FocusBlendNoAfterRender, AddByQty;
    private int? MenuBlendId;
    private bool OpenMoreAfterRender, FocusStraightAfterRender;
    private long MorePopupGeneration;
    private decimal? Packs1, Qty1, Packs2, Qty2, BalanceQty;
    private DialogKind Dialog;
    private ElementReference DialogElement, MorePopupElement, PageElement;
        private bool InfoPopoversReady;
    private InputText? BlendNoInput;
    private IJSObjectReference? DialogModule, ReportModule;
    private DotNetObjectReference<CreateBlend>? DialogCallback;
    private string SearchText => string.IsNullOrWhiteSpace(Search) ? "all" : Search.Trim();
    private string DialogTitle => Dialog switch
    {
        DialogKind.Blend => Selected is null ? "Create blend" : "Edit blend",
        DialogKind.Delete => "Confirm deletion",
        DialogKind.TeaBoard => "Confirm blend status",
        DialogKind.Lines => "Blend lines",
        DialogKind.DownloadOptions => $"Download options - {Selected?.BlendNo}",
        DialogKind.Summary => $"Blend summary - {Selected?.BlendNo}",
        DialogKind.Stores => $"Stores Instructions - {Selected?.BlendNo}",
        DialogKind.Remove => "Remove line",
        DialogKind.Stock => "Add lines",
        DialogKind.AddStraight => "Add straight line",
        DialogKind.AddBalance => "Add blend balance",
        _ => "Blend"
    };
    private PlannedLine PlannedFirst => Plan(StraightGroup?.First, Packs1, Qty1);
    private PlannedLine PlannedRepeated => Plan(StraightGroup?.Repeated, Packs2, Qty2);

    private static string FormatAmount(decimal? value) => value?.ToString("N2", CultureInfo.InvariantCulture) ?? string.Empty;
    private static string SummaryAmount(decimal? value, bool kilograms = false) => value is null ? "Not available" : FormatAmount(value) + (kilograms ? " kg" : "");
    private static string SummaryFlag(bool? value) => value is null ? "Not available" : value.Value ? "Yes" : "No";
    private string FormatDate(string? value) => CompanyDateFormats.Format(value, DateFormat);
    private string SummaryDate(string? value) => string.IsNullOrWhiteSpace(value) ? "Not available" : FormatDate(value);

    private PlannedLine Plan(StraightLineStockRecord? stock, decimal? packs, decimal? qty)
    {
        if (stock is null) return new(0, 0);
        var available = stock.Qty ?? 0;
        if (AddByQty)
        {
            var q = qty ?? 0;
            var p = q <= 0 || stock.NetWeight <= 0 ? 0 : Math.Min(stock.Packs, Math.Ceiling(q / stock.NetWeight));
            return new(stock.Packs == 0 ? 0 : p, q);
        }
        var pk = packs ?? 0;
        var byPacks = pk * stock.NetWeight;
        return new(pk, byPacks >= available ? available : byPacks);
    }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
            var company = await GetCompanyAsync(user);
            if (company is null) return;
            CompanyId = company.Id; MappingId = company.MappingId; CompanyName = company.Name; DateFormat = company.DateFormat;
            await LoadPermissionsAsync(user, company.Id);
            if (CanView) BlendItems = Blends.GetBlendList("all", company.MappingId);
        }
        catch (SqlException ex) { Logger.LogError(ex, "Unable to load blends for {CompanyId}", CompanyId); PageError = "Blends could not be loaded. Reload the page and try again."; }
        finally { Loading = false; }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!InfoPopoversReady && !Loading && BlendItems.Count > 0)
        {
            InfoPopoversReady = true;
            try
            {
                DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
                await DialogModule.InvokeVoidAsync("initializeList", PageElement);
            }
            catch (JSException ex) { Logger.LogError(ex, "Unable to initialize blend detail popups"); }
        }
        if (OpenMoreAfterRender && MenuBlendId is not null)
        {
            OpenMoreAfterRender = false;
            try
            {
                DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
                DialogCallback ??= DotNetObjectReference.Create(this);
                await DialogModule.InvokeVoidAsync("showMorePopup", MorePopupElement, DialogCallback, MorePopupGeneration);
            }
            catch (JSException ex)
            {
                Logger.LogError(ex, "Unable to open blend actions popup");
                CloseMore();
                Error = "The blend actions popup could not be opened. Please try again or update your browser.";
                StateHasChanged();
            }
        }
        if (OpenAfterRender)
        {
            OpenAfterRender = false;
            DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
            DialogCallback ??= DotNetObjectReference.Create(this);
            await DialogModule.InvokeVoidAsync("show", DialogElement, DialogCallback, nameof(CancelFromDialogAsync));
        }
        if (FocusBlendNoAfterRender && Dialog == DialogKind.Blend && Selected is null && !Form.AutoNumber && !Busy)
        {
            FocusBlendNoAfterRender = false;
            if (BlendNoInput?.Element is { } element) await element.FocusAsync();
        }
        if (FocusStraightAfterRender && Dialog == DialogKind.AddStraight && StraightGroup is not null && !Busy && !Closing)
        {
            FocusStraightAfterRender = false;
            var inputId = $"add-{(AddByQty ? "qty" : "packs")}{(StraightGroup.First is not null ? "1" : "2")}";
            DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
            await DialogModule.InvokeVoidAsync("focusStraightAllocation", DialogElement, inputId);
        }
    }

    [JSInvokable]
    public Task CancelFromDialogAsync() => InvokeAsync(async () => { await CloseDialogAsync(); StateHasChanged(); });
    public async ValueTask DisposeAsync()
    {
        DialogCallback?.Dispose();
        if (DialogModule is not null) { try { await DialogModule.InvokeVoidAsync("disposeList", PageElement); await DialogModule.InvokeVoidAsync("disposeStoresPrint"); await DialogModule.DisposeAsync(); } catch (JSDisconnectedException) { } }
        if (ReportModule is not null) { try { await ReportModule.InvokeVoidAsync("disposePdfViewer"); await ReportModule.DisposeAsync(); } catch (JSDisconnectedException) { } }
    }

    private async Task<WorkingCompany?> GetCompanyAsync(ClaimsPrincipal user)
    {
        if (!Guid.TryParse(user.FindFirst(BlendClaims.CompanyId)?.Value, out var id)) return null;
        var company = await Database.Companies.AsNoTracking().Where(c => c.Id == id).Select(c => new { c.Id, c.Name, c.CompanyNumber, c.DateFormat, c.IsEnabled, c.SubscriptionStartDate, c.SubscriptionEndDate }).SingleOrDefaultAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (company is null || !company.IsEnabled || today < company.SubscriptionStartDate || today > company.SubscriptionEndDate) return null;
        if (!user.IsInRole(BlendRoles.Admin))
        {
            var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId is null || !await Database.UserCompanies.AsNoTracking().AnyAsync(m => m.CompanyId == id && m.UserId == userId)) return null;
        }
        return new(company.Id, company.Name, company.CompanyNumber, company.DateFormat);
    }

    private async Task LoadPermissionsAsync(ClaimsPrincipal user, Guid companyId)
    {
        CanPrint = CanViewSummary = false;
        if (user.IsInRole(BlendRoles.Admin)) { CanView = CanCreate = CanEdit = CanDelete = CanPrint = CanViewSummary = true; return; }
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var roleIds = user.FindAll(BlendClaims.RoleId).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray();
        var menus = await Database.MenuItems.AsNoTracking().Where(m => m.CompanyId == companyId).Select(m => new { m.Id, m.Path }).ToListAsync();
        var ids = menus.Where(m => string.Equals(m.Path.TrimEnd('/'), PagePath, StringComparison.OrdinalIgnoreCase)).Select(m => m.Id).ToArray();
        CanView = userId is not null && await Database.MenuItemRoles.AsNoTracking().AnyAsync(m => ids.Contains(m.MenuItemId) && roleIds.Contains(m.RoleId) && m.Role.CompanyId == companyId && Database.UserRoles.Any(r => r.UserId == userId && r.RoleId == m.RoleId));
        var keys = await Database.RoleOperations.AsNoTracking().Where(a => userId != null && roleIds.Contains(a.RoleId) && a.Role.CompanyId == companyId && Database.UserRoles.Any(r => r.UserId == userId && r.RoleId == a.RoleId) && ids.Contains(a.Operation.MenuItemId) && Database.MenuItemRoles.Any(m => m.MenuItemId == a.Operation.MenuItemId && m.RoleId == a.RoleId)).Select(a => a.Operation.Key).ToListAsync();
        CanCreate = keys.Contains("create", StringComparer.OrdinalIgnoreCase); CanEdit = keys.Contains("edit", StringComparer.OrdinalIgnoreCase); CanDelete = keys.Contains("delete", StringComparer.OrdinalIgnoreCase);
        CanViewSummary = keys.Contains("print", StringComparer.OrdinalIgnoreCase);
        // Download reuses the Blend Reports Print permission.
        var reportIds = menus.Where(m => string.Equals(m.Path.TrimEnd('/'), ReportsPath, StringComparison.OrdinalIgnoreCase)).Select(m => m.Id).ToArray();
        CanPrint = userId is not null && await Database.RoleOperations.AsNoTracking().AnyAsync(a => roleIds.Contains(a.RoleId) && a.Role.CompanyId == companyId && a.Operation.Key.ToLower() == "print" && reportIds.Contains(a.Operation.MenuItemId) && Database.UserRoles.Any(r => r.UserId == userId && r.RoleId == a.RoleId) && Database.MenuItemRoles.Any(m => m.MenuItemId == a.Operation.MenuItemId && m.RoleId == a.RoleId));
    }

    private async Task<WorkingCompany?> CheckContextAsync(string? operation = null)
    {
        var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
        var company = await GetCompanyAsync(user);
        if (company is null || company.Id != CompanyId || company.MappingId != MappingId) { Error = "The working company changed or is unavailable. Reload the page."; return null; }
        await LoadPermissionsAsync(user, company.Id);
        if (!CanView) { Error = "Your role no longer has access to Create Blend."; return null; }
        if (operation is not null && !(operation switch { "create" => CanCreate, "edit" => CanEdit, "delete" => CanDelete, _ => false })) { Error = "Your role is not permitted to perform this operation."; return null; }
        return company;
    }

    // Most blend procedures take no company id, so confirm the blend belongs to the working company first.
    private BlendRecord? OwnedBlend(int companyId, bool requireEditable)
    {
        var blend = Selected is null ? null : Blends.GetBlendList("all", companyId).FirstOrDefault(b => b.Id == Selected.Id);
        if (blend is null) { Error = "The blend is no longer available. Refresh and reopen it."; return null; }
        if (requireEditable && (blend.IsClosed || blend.IsTeaBoardEnabled)) { Error = "The blend is closed or enabled for production and cannot be changed."; return null; }
        Selected = blend;
        return blend;
    }

    private async Task<string?> GetUserAsync()
    {
        var name = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 45) { Error = "Your account name cannot be recorded by the blend database."; return null; }
        return name;
    }

    private void ReportFailure(Exception ex, string action)
    {
        Logger.LogError(ex, "Unable to {Action}", action);
        Error = ex is SqlException or ArgumentException or InvalidOperationException ? ex.Message : $"Unable to {action}.";
    }

    private void OpenDialog(DialogKind kind) { Dialog = kind; Error = null; Success = null; OpenAfterRender = true; }
    private void ShowDialog(DialogKind kind) { Dialog = kind; Error = null; FocusStraightAfterRender = false; }
    private async Task CloseDialogAsync()
    {
        if (Busy || Closing) return;
        Closing = true;
        try
        {
            if (DialogModule is not null) await DialogModule.InvokeVoidAsync("close", DialogElement);
            Dialog = DialogKind.None; Selected = null; Details = null; TraceSummary = null; RemoveTarget = null; StraightGroup = null; BalanceTarget = null; Error = null;
            InstructionItems = []; InstructionTarget = null; InstructionText = "";
            FocusBlendNoAfterRender = false; FocusStraightAfterRender = false;
        }
        finally { Closing = false; }
    }
    private void BackToLines() { if (Busy || Closing) return; RemoveTarget = null; StraightGroup = null; BalanceTarget = null; ShowDialog(DialogKind.Lines); }
    private void OnAddModeChanged(ChangeEventArgs e)
    {
        var first = PlannedFirst;
        var repeated = PlannedRepeated;
        Packs1 = first.Packs; Qty1 = first.Qty;
        Packs2 = repeated.Packs; Qty2 = repeated.Qty;
        AddByQty = e.Value?.ToString() == "qty";
        FocusStraightAfterRender = true;
    }

    private async Task SearchKeyAsync(KeyboardEventArgs e) { if (e.Key == "Enter") await SearchAsync(); }
    private async Task SearchAsync()
    {
        if (Busy) return;
        try { var company = await CheckContextAsync(); if (company is null) return; var search = SearchText; BlendItems = Blends.GetBlendList(search, company.MappingId); AppliedSearch = search; Error = null; }
        catch (SqlException ex) { ReportFailure(ex, "search blends"); }
    }

    private async Task RefreshListAsync(int mappingId)
    {
        try { BlendItems = Blends.GetBlendList(AppliedSearch, mappingId); }
        catch (SqlException ex) { Logger.LogError(ex, "Unable to refresh blends"); Error = "The change was saved, but blends could not be refreshed."; }
        await Task.CompletedTask;
    }

    private async Task FinishAsync(int mappingId, string message)
    {
        if (DialogModule is not null) await DialogModule.InvokeVoidAsync("close", DialogElement);
        Dialog = DialogKind.None; Selected = null; Success = message;
        await RefreshListAsync(mappingId);
    }

    private async Task LoadContractsAsync(int mappingId, BlendRecord? current)
    {
        var list = Contracts.GetOpenContractList(mappingId).ToList();
        if (current is not null && list.All(c => c.ContractId != current.Contract))
            list.Add(new BuyerContract { ContractId = current.Contract, ContractName = current.ContractName });
        ContractItems = list;
        StandardItems = []; ExistingBlends = [];
        await Task.CompletedTask;
    }

    private async Task BeginCreate()
    {
        if (Busy || !CanCreate) return;
        Busy = true;
        try
        {
            var company = await CheckContextAsync("create"); if (company is null) return;
            await LoadContractsAsync(company.MappingId, null);
            Selected = null; Form = new(); ManualBlendNo = null; FocusBlendNoAfterRender = false;
            OpenDialog(DialogKind.Blend);
            LoadDocumentPreview(company.MappingId);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "load contracts"); }
        finally { Busy = false; }
    }

    private void LoadDocumentPreview(int companyId)
    {
        Form.BlendNo = null;
        try
        {
            var number = Documents.GetDocumentNo(2, companyId).FormattedDocNo;
            if (string.IsNullOrWhiteSpace(number) || number.Length > 10)
                throw new InvalidOperationException("The formatted blend document number must contain at most 10 characters.");
            Form.BlendNo = number;
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException)
        {
            Logger.LogError(ex, "Unable to obtain blend document number for company {CompanyId}", companyId);
            Error = "The blend number preview is unavailable or invalid. Check its configuration and select auto-generation again to retry, or enter a manual number.";
        }
    }

    private async Task OnAutoNumberChangedAsync(ChangeEventArgs e)
    {
        if (Busy || Dialog != DialogKind.Blend || Selected is not null) return;
        var autoNumber = e.Value is true;
        if (autoNumber == Form.AutoNumber) return;
        Error = null;
        if (!autoNumber)
        {
            Form.AutoNumber = false;
            Form.BlendNo = ManualBlendNo;
            FocusBlendNoAfterRender = true;
            return;
        }
        ManualBlendNo = Form.BlendNo;
        Form.AutoNumber = true;
        Form.BlendNo = null;
        FocusBlendNoAfterRender = false;
        Busy = true;
        try
        {
            var company = await CheckContextAsync("create");
            if (company is not null) LoadDocumentPreview(company.MappingId);
        }
        catch (SqlException ex) { Logger.LogError(ex, "Unable to check access for blend number preview"); Error = "The blend number preview could not be loaded. Try again."; }
        finally { Busy = false; }
    }

    private async Task BeginEdit(BlendRecord blend)
    {
        if (Busy || !CanEdit || blend.IsClosed) return;
        Busy = true;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            Selected = blend;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null || owned.IsClosed) { Selected = null; return; }
            await LoadContractsAsync(company.MappingId, owned);
            StandardItems = Contracts.GetBuyerContractDetailById(owned.Contract);
            ExistingBlends = Contracts.GetBlendListByConAndStanList(owned.Contract, owned.Standard);
            DateTime? completion = DateTime.TryParse(owned.DateOfCompletion, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
            Form = new() { AutoNumber = false, BlendNo = owned.BlendNo, ContractId = owned.Contract, StandardId = owned.Standard, ExportQty = owned.ExportQty, CompletionDate = completion };
            OpenDialog(DialogKind.Blend);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { Selected = null; ReportFailure(ex, "load the blend"); }
        finally { Busy = false; }
    }

    private async Task OnContractChangedAsync(ChangeEventArgs e)
    {
        Form.ContractId = int.TryParse(e.Value?.ToString(), out var id) ? id : 0;
        Form.StandardId = 0; StandardItems = []; ExistingBlends = [];
        if (Form.ContractId <= 0) return;
        try { StandardItems = Contracts.GetBuyerContractDetailById(Form.ContractId); }
        catch (SqlException ex) { ReportFailure(ex, "load standards"); }
        await Task.CompletedTask;
    }

    private void OnStandardChanged(ChangeEventArgs e)
    {
        Form.StandardId = int.TryParse(e.Value?.ToString(), out var id) ? id : 0;
        ExistingBlends = [];
        if (Form.StandardId <= 0) return;
        try { ExistingBlends = Contracts.GetBlendListByConAndStanList(Form.ContractId, Form.StandardId); }
        catch (SqlException ex) { ReportFailure(ex, "load existing blends"); }
    }

    private async Task SaveBlendAsync()
    {
        if (Busy || Closing || Dialog != DialogKind.Blend) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync(Selected is null ? "create" : "edit"); if (company is null) return;
            var user = await GetUserAsync(); if (user is null) return;
            if (Form.ContractId <= 0 || ContractItems.All(c => c.ContractId != Form.ContractId)) { Error = "Select a contract."; return; }
            if (Form.StandardId <= 0 || StandardItems.All(s => s.StandardId != Form.StandardId)) { Error = "Select a standard."; return; }
            if (Form.ExportQty is null or < 0) { Error = "Enter a valid export quantity."; return; }
            if (Form.CompletionDate is null) { Error = "Select the date of completion."; return; }
            var record = new BlendRecord
            {
                BlendNo = Form.BlendNo?.Trim(), Contract = Form.ContractId, Standard = Form.StandardId, ExportQty = Form.ExportQty.Value,
                DateOfCompletion = Form.CompletionDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), CompanyId = company.MappingId, User = user
            };
            string message;
            if (Selected is null)
            {
                record.IsAutoDocNo = Form.AutoNumber;
                if (string.IsNullOrWhiteSpace(record.BlendNo)) { Error = Form.AutoNumber ? "The blend number preview is unavailable. Select auto-generation again to retry, or enter a manual number." : "Enter a blend number."; return; }
                var createdNumber = Blends.CreateBlend(record);
                message = $"Blend {createdNumber} saved.";
            }
            else
            {
                var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
                if (owned.IsClosed) { Error = "The blend is closed and cannot be edited."; return; }
                record.Id = owned.Id;
                Blends.UpdateBlend(record);
                message = "Blend saved.";
            }
            await FinishAsync(company.MappingId, message);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "save the blend"); }
        finally { Busy = false; }
    }

    private void BeginDelete(BlendRecord blend) { if (Busy || !CanDelete || blend.IsClosed || blend.LineQty > 0) return; Selected = blend; OpenDialog(DialogKind.Delete); }
    private async Task DeleteBlendAsync()
    {
        if (Busy || Dialog != DialogKind.Delete || Selected is null) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("delete"); if (company is null) return;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            if (owned.IsClosed || owned.LineQty > 0) { Error = "Only open blends without lines can be deleted."; return; }
            Blends.DeleteBlend(owned.Id);
            await FinishAsync(company.MappingId, "Blend deleted.");
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "delete the blend"); }
        finally { Busy = false; }
    }

    private void BeginTeaBoard(BlendRecord blend) { if (Busy || blend.IsClosed || !(blend.IsTeaBoardEnabled ? CanDelete : CanEdit)) return; Selected = blend; OpenDialog(DialogKind.TeaBoard); }
    private async Task ChangeTeaBoardAsync()
    {
        if (Busy || Dialog != DialogKind.TeaBoard || Selected is null) return;
        Busy = true; Error = null;
        try
        {
            var enabled = Selected.IsTeaBoardEnabled;
            var company = await CheckContextAsync(enabled ? "delete" : "edit"); if (company is null) return;
            var user = await GetUserAsync(); if (user is null) return;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            if (owned.IsClosed || owned.IsTeaBoardEnabled != enabled) { Error = "The blend status changed. Refresh and try again."; return; }
            if (enabled) Blends.DisableTeaBoard(owned.Id, user); else Blends.EnableTeaBoard(owned.Id, user);
            await FinishAsync(company.MappingId, "Blend status updated.");
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "change the blend status"); }
        finally { Busy = false; }
    }

    private void ToggleMore(BlendRecord blend)
    {
        if (Busy) return;
        if (MenuBlendId == blend.Id) { CloseMore(); return; }
        MenuBlendId = blend.Id;
        MorePopupGeneration++;
        OpenMoreAfterRender = true;
    }
    private void CloseMore() { MenuBlendId = null; OpenMoreAfterRender = false; }
    [JSInvokable]
    public Task MorePopupClosedAsync(long generation) => InvokeAsync(() =>
    {
        if (generation == MorePopupGeneration && MenuBlendId is not null) { CloseMore(); StateHasChanged(); }
    });
    private void MoreTeaBoard(BlendRecord blend) { CloseMore(); BeginTeaBoard(blend); }

    private async Task OpenSummaryAsync(BlendRecord blend)
    {
        MenuBlendId = null;
        if (Busy) return;
        Busy = true;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            if (!CanViewSummary) { Error = "Your role no longer has the Create Blend Print permission."; return; }
            Selected = blend;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) { Selected = null; return; }
            TraceSummary = Blends.GetBlendTraceSummary(owned.Id);
            OpenDialog(DialogKind.Summary);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { Selected = null; TraceSummary = null; ReportFailure(ex, "load the blend summary"); }
        finally { Busy = false; }
    }

    private async Task OpenStoresAsync(BlendRecord blend)
    {
        CloseMore();
        if (Busy || Closing) return;
        Busy = true; Error = Success = null;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            if (!CanViewSummary) { Error = "Your role no longer has the Create Blend Print permission."; return; }
            Selected = blend;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) { Selected = null; return; }
            InstructionItems = StoresInstructions.Get(owned.Id, company.MappingId);
            InstructionText = ""; InstructionTarget = null;
            OpenDialog(DialogKind.Stores);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { Selected = null; ReportFailure(ex, "load stores instructions"); }
        finally { Busy = false; }
    }

    private void ConfirmInstructionRemoval(StoresInstructionRecord item)
    {
        if (Busy || Closing || !CanEdit || Dialog != DialogKind.Stores) return;
        InstructionTarget = item; Error = Success = null;
    }
    private void CancelInstructionRemoval() { if (!Busy && !Closing) { InstructionTarget = null; Error = null; } }

    private async Task AddInstructionAsync()
    {
        if (Busy || Closing || Dialog != DialogKind.Stores || Selected is null) return;
        Busy = true; Error = Success = null;
        try
        {
            var company = await CheckContextAsync("create"); if (company is null) return;
            if (!CanViewSummary) { Error = "Your role no longer has the Create Blend Print permission."; return; }
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            InstructionItems = StoresInstructions.Add(owned.Id, company.MappingId, InstructionText);
            InstructionText = ""; InstructionTarget = null; Success = "Instruction added.";
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "add the stores instruction"); }
        finally { Busy = false; }
    }

    private async Task RemoveInstructionAsync()
    {
        if (Busy || Closing || Dialog != DialogKind.Stores || Selected is null || InstructionTarget is null) return;
        Busy = true; Error = Success = null;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            if (!CanViewSummary) { Error = "Your role no longer has the Create Blend Print permission."; return; }
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            InstructionItems = StoresInstructions.Remove(owned.Id, company.MappingId, InstructionTarget.Id);
            InstructionTarget = null; Success = "Instruction removed.";
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "remove the stores instruction"); }
        finally { Busy = false; }
    }

    private async Task PrintInstructionsAsync()
    {
        if (Busy || Closing || Dialog != DialogKind.Stores || Selected is null) return;
        Busy = true; Error = Success = null;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            if (!CanViewSummary) { Error = "Your role no longer has the Create Blend Print permission."; return; }
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            InstructionItems = StoresInstructions.Get(owned.Id, company.MappingId);
            if (InstructionItems.Count == 0) { Error = "Add an instruction before printing."; return; }
            if (string.IsNullOrWhiteSpace(owned.BlendNo)) { Error = "The blend number is unavailable. Reopen the blend and try again."; return; }
            if (Environment.IsDevelopment())
            {
                var document = StoresPdf.Generate(company.Name, owned.BlendNo, InstructionItems);
                ReportModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./js/pdf-report-viewer.js");
                await ReportModule.InvokeVoidAsync("showPdf", document, $"Stores Instructions - {owned.BlendNo}");
            }
            else
            {
                DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
                await DialogModule.InvokeVoidAsync("printStoresInstructions", company.Name, owned.BlendNo, InstructionItems.Select(item => item.Instruction).ToArray());
            }
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException or JSException) { ReportFailure(ex, "print stores instructions"); }
        finally { Busy = false; }
    }

    private string? DownloadPermissionReason(BlendRecord blend) => !CanPrint ? "Requires the Blend Reports Print permission." : blend.LineQty <= 0 ? "Add blend lines before downloading." : !blend.IsTeaBoardEnabled ? "Enable production before downloading." : null;

    private async Task OpenDownloadOptionsAsync(BlendRecord blend)
    {
        MenuBlendId = null;
        if (Busy) return;
        Busy = true;
        Error = Success = null;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            if (!CanPrint) { Error = "Your role no longer has the Blend Reports Print permission."; return; }
            if (blend.LineQty <= 0 || !blend.IsTeaBoardEnabled) { Error = "Download is available only for blends with lines enabled for production."; return; }
            Selected = blend;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) { Selected = null; return; }
            if (owned.LineQty <= 0 || !owned.IsTeaBoardEnabled) { Selected = null; Error = "Download is available only for blends with lines enabled for production."; return; }
            OpenDialog(DialogKind.DownloadOptions);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { Selected = null; ReportFailure(ex, "open blend download options"); }
        finally { Busy = false; }
    }

    private async Task DownloadFileAsync(BlendDownloadKind kind)
    {
        if (Busy || Dialog != DialogKind.DownloadOptions || Selected is null) return;
        Busy = true;
        Error = Success = null;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            if (!CanPrint) { Error = "Your role no longer has the Blend Reports Print permission."; return; }
            var selected = Selected;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) return;
            if (owned.Id != selected.Id || owned.LineQty <= 0 || !owned.IsTeaBoardEnabled) { Error = "Download is available only for blends with lines enabled for production."; return; }
            var file = await Task.Run(() => BlendDownloads.Generate(owned.Id, owned.BlendNo ?? selected.BlendNo ?? "blend", kind));
            DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
            await DialogModule.InvokeVoidAsync("downloadFile", file.FileName, file.ContentType, file.Content);
            Success = $"{file.FileName} downloaded.";
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException or JSException)
        {
            Logger.LogError(ex, "Unable to download blend export for {CompanyId}", CompanyId);
            Error = "The blend export could not be downloaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task OpenLinesAsync(BlendRecord blend)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            var company = await CheckContextAsync(); if (company is null) return;
            Selected = blend;
            var owned = OwnedBlend(company.MappingId, false); if (owned is null) { Selected = null; return; }
            Details = Blends.GetBlendById(owned.Id);
            OpenDialog(DialogKind.Lines);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { Selected = null; ReportFailure(ex, "load the blend lines"); }
        finally { Busy = false; }
    }

    private async Task ReloadLinesAsync(int mappingId, string message)
    {
        Success = message;
        Details = Blends.GetBlendById(Selected!.Id);
        await RefreshListAsync(mappingId);
        Selected = BlendItems.FirstOrDefault(b => b.Id == Selected.Id) ?? Selected;
    }

    private void BeginRemove(BlendDetailRecord detail) { if (Busy || Closing || !CanDelete) return; RemoveTarget = detail; ShowDialog(DialogKind.Remove); Success = null; }
    private async Task RemoveLineAsync()
    {
        if (Busy || Dialog != DialogKind.Remove || Selected is null || RemoveTarget is null) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("delete"); if (company is null) return;
            var user = await GetUserAsync(); if (user is null) return;
            var owned = OwnedBlend(company.MappingId, true); if (owned is null) return;
            var d = RemoveTarget;
            Blends.RemoveItem(new BlendItemRecord { BlendDetailId = d.BlendDetailId, BlendId = owned.Id, StockId = d.Id, StockItemId = d.StockItemId, ItemName = d.BoxNo, Packs = d.Packs, BlendQty = d.Qty, RowVersion = d.RowVersion, User = user });
            RemoveTarget = null; ShowDialog(DialogKind.Lines);
            await ReloadLinesAsync(company.MappingId, "Line removed.");
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "remove the line"); }
        finally { Busy = false; }
    }

    private async Task OpenStockAsync()
    {
        if (Busy || Closing || !CanEdit || Dialog != DialogKind.Lines || Selected is null) return;
        StockMode = "StraightLine"; SearchBy = "BoxNo"; StockSearch = "";
        StraightStock = []; BalanceStock = [];
        BeginStock();
        await SearchStockAsync();
    }

    private void BeginStock() { if (Busy || !CanEdit) return; StraightGroup = null; BalanceTarget = null; ShowDialog(DialogKind.Stock); }
    private async Task StockKeyAsync(KeyboardEventArgs e) { if (e.Key == "Enter") await SearchStockAsync(); }
    private async Task SearchStockAsync()
    {
        if (Busy || Closing) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            var search = string.IsNullOrWhiteSpace(StockSearch) ? "all" : StockSearch.Trim();
            if (StockMode == "StraightLine") StraightStock = Blends.GetStraightLineStock(search, company.MappingId, SearchBy);
            else BalanceStock = Blends.GetBlendStock(search, company.MappingId);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "search stock"); }
        finally { Busy = false; }
    }

    private async Task BeginAddStraightAsync(StraightLineStockRecord stock)
    {
        if (Busy || Closing || !CanEdit || string.IsNullOrWhiteSpace(stock.BoxNo)) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            if (OwnedBlend(company.MappingId, true) is null) return;
            var group = Blends.GetStraightLineStockByBoxNo(stock.BoxNo);
            if (group is null || (group.First is null && group.Repeated is null)) { Error = "No stock found for this box."; return; }
            StraightGroup = group; AddByQty = false;
            Packs1 = group.First?.Packs; Qty1 = group.First?.Qty;
            Packs2 = group.Repeated?.Packs; Qty2 = group.Repeated?.Qty;
            ShowDialog(DialogKind.AddStraight);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "load the stock line"); }
        finally { Busy = false; }
    }

    private string? ValidateLine(StraightLineStockRecord? stock, PlannedLine plan)
    {
        if (stock is null) return null;
        var available = stock.Qty ?? 0;
        if (plan.Packs < 0 || plan.Qty < 0) return "Packs and quantity cannot be negative.";
        if (plan.Packs > stock.Packs) return "Packs exceed the available packs.";
        if (plan.Qty > available) return "Quantity exceeds the available stock.";
        if (plan.Qty > 0 && plan.Qty == available && plan.Packs < stock.Packs) return "Use all packs when allocating the full quantity.";
        return null;
    }

    private async Task AddStraightAsync()
    {
        if (Busy || Dialog != DialogKind.AddStraight || StraightGroup is null) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            var user = await GetUserAsync(); if (user is null) return;
            var owned = OwnedBlend(company.MappingId, true); if (owned is null) return;
            var first = PlannedFirst; var repeated = PlannedRepeated;
            if (first.Qty <= 0 && repeated.Qty <= 0) { Error = "No blend quantity to add."; return; }
            Error = ValidateLine(StraightGroup.First, first) ?? ValidateLine(StraightGroup.Repeated, repeated);
            if (Error is not null) return;
            var added = 0;
            try
            {
                foreach (var (stock, plan) in new[] { (StraightGroup.First, first), (StraightGroup.Repeated, repeated) })
                {
                    if (stock is null || plan.Qty <= 0) continue;
                    Blends.AddItem(new BlendItemRecord { BlendId = owned.Id, StockId = stock.Id, StockItemId = stock.StockItemId, ItemName = stock.BoxNo, Packs = plan.Packs, BlendQty = plan.Qty, User = user });
                    added++;
                }
            }
            catch when (added > 0) { await ReloadLinesAsync(company.MappingId, "One of the two lines was added before an error occurred. Review the blend lines."); throw; }
            StraightGroup = null;
            ShowDialog(DialogKind.Lines);
            await ReloadLinesAsync(company.MappingId, "Straight line added.");
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "add the straight line"); }
        finally { Busy = false; }
    }

    private void BeginAddBalance(BlendStockRecord stock) { if (Busy || Closing || !CanEdit) return; BalanceTarget = stock; BalanceQty = stock.Qty; ShowDialog(DialogKind.AddBalance); }
    private async Task AddBalanceAsync()
    {
        if (Busy || Dialog != DialogKind.AddBalance || BalanceTarget is null) return;
        Busy = true; Error = null;
        try
        {
            var company = await CheckContextAsync("edit"); if (company is null) return;
            var user = await GetUserAsync(); if (user is null) return;
            var owned = OwnedBlend(company.MappingId, true); if (owned is null) return;
            if (BalanceQty is null or <= 0 || BalanceQty > BalanceTarget.Qty) { Error = "Enter a quantity between zero and the available quantity."; return; }
            if (BalanceTarget.StockItemId == owned.Id) { Error = "A blend cannot be added to itself."; return; }
            Blends.AddItem(new BlendItemRecord { BlendId = owned.Id, StockId = BalanceTarget.Id, StockItemId = BalanceTarget.StockItemId, ItemName = BalanceTarget.StockName, Packs = 0, BlendQty = BalanceQty.Value, User = user });
            BalanceTarget = null;
            ShowDialog(DialogKind.Lines);
            await ReloadLinesAsync(company.MappingId, "Blend balance added.");
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException) { ReportFailure(ex, "add the blend balance"); }
        finally { Busy = false; }
    }

    private sealed record WorkingCompany(Guid Id, string Name, int MappingId, string DateFormat);
    private sealed record PlannedLine(decimal Packs, decimal Qty);
    private sealed class BlendInput
    {
        public bool AutoNumber { get; set; } = true;
        public string? BlendNo { get; set; }
        public int ContractId { get; set; }
        public int StandardId { get; set; }
        public decimal? ExportQty { get; set; }
        public DateTime? CompletionDate { get; set; } = DateTime.Today;
    }
    private enum DialogKind { None, Blend, Delete, TeaBoard, Lines, DownloadOptions, Summary, Stores, Remove, Stock, AddStraight, AddBalance }
}
