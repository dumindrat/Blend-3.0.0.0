using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BusinessService;
using Blend.BusinessService.RejectLines;
using Blend.DataService.BlendCreation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;

namespace Blend.BlazorApp.Components.Pages;

public partial class LineRejectShort
{
    private const string PagePath = "/Operations/LineRejectShort";
    private IReadOnlyList<StraightLineStockRecord> Items = [];
    private Guid? CompanyId;
    private int? MappingId;
    private string? CompanyName, Error, Success, DialogError;
    private string Search = "", DateFormat = CompanyDateFormats.MonthFirst, Reason = "";
    private bool Loading = true, Busy, CanView, CanReject, CanShort, Confirming, OpenAfterRender;
    private AdjustKind Kind;
    private StraightLineStockRecord? Selected;
    private decimal? PacksInput, QtyInput;
    private ElementReference PageElement, DialogElement;
    private IJSObjectReference? DialogModule;
    private DotNetObjectReference<LineRejectShort>? DialogCallback;

    private decimal RejectQty => Selected is null ? 0 : RejectLines.GetLimits(Selected, PacksInput ?? 0).MaxQty;
    private decimal ShortPacks => Selected is null ? 0 : RejectLines.GetShortPacks(Selected, QtyInput ?? 0);
    private decimal AdjustPacks => Kind == AdjustKind.Reject ? PacksInput ?? 0 : ShortPacks;
    private decimal AdjustQty => Kind == AdjustKind.Reject ? RejectQty : QtyInput ?? 0;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
            var company = await GetCompanyAsync(user);
            if (company is null) return;
            CompanyId = company.Id;
            MappingId = company.MappingId;
            CompanyName = company.Name;
            DateFormat = company.DateFormat;
            await LoadPermissionsAsync(user, company.Id);
            if (!CanView) return;
            Items = await Task.Run(() => RejectLines.GetRejectableLines("all", company.MappingId));
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to load straight lines for {CompanyId}", CompanyId);
            Error = "Straight lines could not be loaded. Reload the page and try again.";
        }
        finally { Loading = false; }
    }

    private async Task SearchKeyAsync(KeyboardEventArgs e) { if (e.Key == "Enter") await SearchAsync(); }

    private async Task ClearAsync()
    {
        Search = "";
        await SearchAsync();
    }

    private async Task SearchAsync()
    {
        if (Busy) return;
        Busy = true;
        Error = Success = null;
        try
        {
            var company = await CheckContextAsync();
            if (company is null) { Items = []; return; }
            await LoadItemsAsync(company);
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to search straight lines for {CompanyId}", CompanyId);
            Items = [];
            Error = "Straight lines could not be loaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task LoadItemsAsync(WorkingCompany company)
    {
        var search = string.IsNullOrWhiteSpace(Search) ? "all" : Search.Trim();
        Items = await Task.Run(() => RejectLines.GetRejectableLines(search, company.MappingId));
    }

    private async Task<WorkingCompany?> CheckContextAsync()
    {
        var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
        var company = await GetCompanyAsync(user);
        if (company is null || company.Id != CompanyId || company.MappingId != MappingId)
        {
            CanView = CanReject = CanShort = false;
            Error = "The working company changed or is unavailable. Reload the page.";
            return null;
        }
        await LoadPermissionsAsync(user, company.Id);
        if (!CanView) { Error = "Your role no longer has access to Line Reject & Short."; return null; }
        return company;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            DialogModule = await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/LineRejectShort.razor.js");
            await DialogModule.InvokeVoidAsync("initializeList", PageElement);
        }
        if (!OpenAfterRender) return;
        OpenAfterRender = false;
        DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/LineRejectShort.razor.js");
        DialogCallback ??= DotNetObjectReference.Create(this);
        await DialogModule.InvokeVoidAsync("show", DialogElement, DialogCallback, nameof(CancelFromDialogAsync));
        try { await DialogModule.InvokeVoidAsync("focusStraightAllocation", DialogElement, Kind == AdjustKind.Reject ? "adjust-packs" : "adjust-qty"); }
        catch (JSException ex) { Logger.LogWarning(ex, "Unable to focus the line adjustment input"); }
    }

    [JSInvokable]
    public Task CancelFromDialogAsync() => InvokeAsync(async () => { await CloseCoreAsync(); StateHasChanged(); });

    public async ValueTask DisposeAsync()
    {
        DialogCallback?.Dispose();
        if (DialogModule is not null)
        {
            try
            {
                await DialogModule.InvokeVoidAsync("dispose", DialogElement);
                await DialogModule.InvokeVoidAsync("disposeList", PageElement);
                await DialogModule.DisposeAsync();
            }
            catch (JSDisconnectedException) { }
        }
    }

    private async Task OpenAsync(StraightLineStockRecord line, AdjustKind kind)
    {
        if (Busy || Kind != AdjustKind.None) return;
        Busy = true;
        Error = Success = DialogError = null;
        try
        {
            var company = await CheckContextAsync();
            if (company is null) return;
            if (!(kind == AdjustKind.Reject ? CanReject : CanShort)) { Error = $"Your role does not have the {kind} permission."; return; }
            Selected = line;
            Kind = kind;
            Reason = "";
            Confirming = false;
            PacksInput = line.Packs;
            QtyInput = line.Qty;
            OpenAfterRender = true;
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to open the {Kind} drawer for {CompanyId}", kind, CompanyId);
            Error = "The permissions could not be checked. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task CloseAsync()
    {
        if (Busy) return;
        await CloseCoreAsync();
    }

    private async Task CloseCoreAsync()
    {
        if (DialogModule is not null) await DialogModule.InvokeVoidAsync("close", DialogElement);
        Kind = AdjustKind.None;
        Selected = null;
        Confirming = false;
        DialogError = null;
    }

    private void RequestSubmit()
    {
        if (Confirming || Selected is null) return;
        DialogError = null;
        if (AdjustPacks <= 0 || AdjustQty <= 0) DialogError = Kind == AdjustKind.Reject ? "Enter the packs to reject." : "Enter the quantity to short.";
        else if (Kind == AdjustKind.Reject && AdjustPacks > Selected.Packs) DialogError = "Packs cannot exceed the available packs.";
        else if (Kind == AdjustKind.Short && AdjustQty > Selected.Qty.GetValueOrDefault()) DialogError = "Quantity cannot exceed the available quantity.";
        else if (string.IsNullOrWhiteSpace(Reason)) DialogError = "A reason is required.";
        else Confirming = true;
    }

    private async Task SubmitAsync()
    {
        if (Busy || Selected is null || Kind == AdjustKind.None) return;
        Busy = true;
        DialogError = null;
        try
        {
            var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
            var company = await CheckContextAsync();
            if (company is null) { DialogError = Error; Error = null; Confirming = false; return; }
            if (!(Kind == AdjustKind.Reject ? CanReject : CanShort)) { DialogError = $"Your role no longer has the {Kind} permission."; Confirming = false; return; }
            var userName = user.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userName)) { DialogError = "Your user name is unavailable. Sign in again and retry."; return; }
            var line = Selected;
            var kind = Kind;
            var packs = AdjustPacks;
            var qty = AdjustQty;
            var reason = Reason;
            var result = await Task.Run(() => kind == AdjustKind.Reject
                ? RejectLines.RejectLine(new RejectLineRequest(line, packs, qty, reason, userName), company.MappingId)
                : RejectLines.ShortLine(new ShortLineRequest(line, qty, reason, userName), company.MappingId));
            if (!result.Succeeded) { DialogError = result.ErrorMessage; Confirming = false; return; }
            var box = line.BoxNo;
            await CloseCoreAsync();
            Success = $"{(kind == AdjustKind.Reject ? "Rejected" : "Shorted")} {packs:N2} packs ({qty:N2} kg) from box {box}.";
            await LoadItemsAsync(company);
        }
        catch (Exception ex) when (ex is SqlException or ArgumentException)
        {
            Logger.LogError(ex, "Unable to save the {Kind} for {CompanyId}", Kind, CompanyId);
            DialogError = "The line could not be saved. Reload the lines and try again.";
            Confirming = false;
        }
        finally { Busy = false; }
    }

    private enum AdjustKind { None, Reject, Short }

    private string FormatDate(string? value) => CompanyDateFormats.Format(value, DateFormat);

    private async Task<WorkingCompany?> GetCompanyAsync(ClaimsPrincipal user)
    {
        if (!Guid.TryParse(user.FindFirst(BlendClaims.CompanyId)?.Value, out var id)) return null;
        var company = await Database.Companies.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new { c.Id, c.Name, c.CompanyNumber, c.DateFormat, c.IsEnabled, c.SubscriptionStartDate, c.SubscriptionEndDate }).SingleOrDefaultAsync();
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
        CanView = CanReject = CanShort = false;
        if (user.IsInRole(BlendRoles.Admin)) { CanView = CanReject = CanShort = true; return; }
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userId is null) return;
        var roleIds = user.FindAll(BlendClaims.RoleId).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray();
        var menus = await Database.MenuItems.AsNoTracking().Where(m => m.CompanyId == companyId).Select(m => new { m.Id, m.Path }).ToListAsync();
        var menuIds = menus.Where(m => string.Equals(m.Path.TrimEnd('/'), PagePath, StringComparison.OrdinalIgnoreCase)).Select(m => m.Id).ToArray();
        CanView = await Database.MenuItemRoles.AsNoTracking().AnyAsync(m => menuIds.Contains(m.MenuItemId) && roleIds.Contains(m.RoleId)
            && m.Role.CompanyId == companyId && Database.UserRoles.Any(r => r.UserId == userId && r.RoleId == m.RoleId));
        if (!CanView) return;
        var keys = await Database.RoleOperations.AsNoTracking().Where(grant => roleIds.Contains(grant.RoleId)
            && grant.Role.CompanyId == companyId && Database.UserRoles.Any(r => r.UserId == userId && r.RoleId == grant.RoleId)
            && menuIds.Contains(grant.Operation.MenuItemId)
            && Database.MenuItemRoles.Any(m => m.MenuItemId == grant.Operation.MenuItemId && m.RoleId == grant.RoleId))
            .Select(grant => grant.Operation.Key).ToListAsync();
        CanReject = keys.Contains("reject", StringComparer.OrdinalIgnoreCase);
        CanShort = keys.Contains("short", StringComparer.OrdinalIgnoreCase);
    }

    private sealed record WorkingCompany(Guid Id, string Name, int MappingId, string DateFormat);
}
