using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Services;
using Blend.BusinessService.Contracts;
using Blend.DataService.BlendCreation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;

namespace Blend.BlazorApp.Components.Pages;

public partial class BlendReports
{
    private const string PagePath = "/Reports/Blend";
    private IReadOnlyList<BlendRecord> Items = [];
    private IReadOnlyList<BuyerContract> ContractItems = [];
    private IReadOnlyList<BuyerContractDetail> StandardItems = [];
    private Guid? CompanyId;
    private int? MappingId;
    private string? CompanyName, Error, DialogError;
    private string Search = "", DateFormat = CompanyDateFormats.MonthFirst;
    private int ContractId, StandardId;
    private bool Loading = true, Busy, CanView, CanPrint, WithValues = true, OpenAfterRender;
    private string Output = "pdf";
    private DialogKind Dialog;
    private BlendRecord? SelectedBlend;
    private ElementReference DialogElement;
    private IJSObjectReference? ReportModule, DialogModule;
    private DotNetObjectReference<BlendReports>? DialogCallback;
    private string? PermissionReason => CanPrint ? null : "Your role does not have the Blend Reports Print permission.";
    private string? ButtonTitle => PermissionReason ?? (!Environment.IsDevelopment() ? "PDF reports are available only in Development." : null);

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
            Items = await Task.Run(() => BlendList.GetBlendList("all", company.MappingId));
            ContractItems = await Task.Run(() => ContractList.GetContractList("all", company.MappingId));
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to load blend reports for {CompanyId}", CompanyId);
            Error = "Blends could not be loaded. Reload the page and try again.";
        }
        finally { Loading = false; }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!OpenAfterRender) return;
        OpenAfterRender = false;
        DialogModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/CreateBlend.razor.js");
        DialogCallback ??= DotNetObjectReference.Create(this);
        await DialogModule.InvokeVoidAsync("show", DialogElement, DialogCallback, nameof(CancelFromDialogAsync));
    }

    [JSInvokable]
    public Task CancelFromDialogAsync() => InvokeAsync(async () => { await CloseDialogAsync(); StateHasChanged(); });

    public async ValueTask DisposeAsync()
    {
        DialogCallback?.Dispose();
        if (DialogModule is not null) { try { await DialogModule.DisposeAsync(); } catch (JSDisconnectedException) { } }
        if (ReportModule is not null)
        {
            try { await ReportModule.InvokeVoidAsync("disposePdfViewer"); await ReportModule.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
    }

    private async Task SearchKeyAsync(KeyboardEventArgs e) { if (e.Key == "Enter") await SearchAsync(); }

    private async Task SearchAsync()
    {
        if (Busy) return;
        Busy = true;
        Error = null;
        try
        {
            var context = await CheckContextAsync();
            if (context is null) { Items = []; return; }
            ContractId = StandardId = 0;
            StandardItems = [];
            var search = string.IsNullOrWhiteSpace(Search) ? "all" : Search.Trim();
            Items = await Task.Run(() => BlendList.GetBlendList(search, context.MappingId));
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to search blend reports for {CompanyId}", CompanyId);
            Items = [];
            Error = "Blends could not be loaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task ContractChangedAsync(ChangeEventArgs e)
    {
        if (Busy) return;
        ContractId = int.TryParse(e.Value?.ToString(), out var id) ? id : 0;
        StandardId = 0;
        StandardItems = [];
        if (ContractId <= 0) { await SearchAsync(); return; }
        Busy = true;
        Error = null;
        try
        {
            var context = await CheckContextAsync();
            if (context is null) return;
            if (ContractItems.All(c => c.ContractId != ContractId)) { ContractId = 0; Error = "Select a valid contract."; return; }
            var contractId = ContractId;
            StandardItems = await Task.Run(() => ContractList.GetBuyerContractDetailById(contractId));
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to load standards for {CompanyId}", CompanyId);
            Error = "Standards could not be loaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task StandardChangedAsync(ChangeEventArgs e)
    {
        if (Busy) return;
        StandardId = int.TryParse(e.Value?.ToString(), out var id) ? id : 0;
        if (StandardId <= 0) return;
        Busy = true;
        Error = null;
        try
        {
            var context = await CheckContextAsync();
            if (context is null) return;
            if (StandardItems.All(s => s.StandardId != StandardId)) { StandardId = 0; Error = "Select a valid standard."; return; }
            var contractId = ContractId;
            var standardId = StandardId;
            var companyBlends = await Task.Run(() => BlendList.GetBlendList("all", context.MappingId));
            var matches = await Task.Run(() => BlendList.GetBlendListByContractAndStandard(contractId, standardId));
            var ids = matches.Select(blend => blend.Id).ToHashSet();
            Items = companyBlends.Where(blend => ids.Contains(blend.Id)).ToArray();
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to filter blend reports for {CompanyId}", CompanyId);
            Items = [];
            Error = "Blends could not be loaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task ClearFilterAsync()
    {
        Search = "";
        await SearchAsync();
    }

    private async Task OpenOptionsAsync(BlendRecord blend)
    {
        if (Busy || Dialog != DialogKind.None) return;
        Busy = true;
        Error = null;
        try
        {
            var context = await CheckContextAsync();
            if (context is null) return;
            if (!CanPrint) { Error = "Your role no longer has the Blend Reports Print permission."; return; }
            SelectedBlend = blend;
            WithValues = true;
            Output = Environment.IsDevelopment() ? "pdf" : "excel";
            DialogError = null;
            Dialog = DialogKind.Options;
            OpenAfterRender = true;
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to open blend report options for {CompanyId}", CompanyId);
            Error = "Report options could not be loaded. Please try again.";
        }
        finally { Busy = false; }
    }

    private async Task CloseDialogAsync()
    {
        if (Busy) return;
        if (DialogModule is not null) await DialogModule.InvokeVoidAsync("close", DialogElement);
        Dialog = DialogKind.None;
        SelectedBlend = null;
        DialogError = null;
    }

    private Task PrintOptionsAsync()
    {
        if (SelectedBlend is null) return Task.CompletedTask;
        if (Output is not ("pdf" or "excel"))
        {
            Logger.LogWarning("Invalid Blend Sheet output selected for {CompanyId}", CompanyId);
            DialogError = "Select a valid report output.";
            return Task.CompletedTask;
        }
        return GenerateAsync(SelectedBlend, BlendReportKind.BlendSheet, new BlendReportOptions(WithValues, Output == "excel"));
    }

    private async Task GenerateAsync(BlendRecord blend, BlendReportKind kind, BlendReportOptions options)
    {
        if (Busy) return;
        Busy = true;
        Error = DialogError = null;
        var fromDialog = Dialog == DialogKind.Options;
        void Fail(string message) { if (fromDialog) DialogError = message; else Error = message; }
        try
        {
            var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
            var context = await CheckContextAsync();
            if (context is null) return;
            if (!CanPrint) { Fail("Your role no longer has the Blend Reports Print permission."); return; }
            var printedBy = user.Identity?.Name;
            if (string.IsNullOrWhiteSpace(printedBy)) { Fail("Your user name is unavailable. Sign in again and retry."); return; }
            var blendId = blend.Id;
            var document = await Task.Run(() => BlendReportsService.Generate(blendId, kind, context.Name, context.MappingId, printedBy, context.DateFormat, options));
            ReportModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/BlendReports.razor.js");
            if (options.Excel) await ReportModule.InvokeVoidAsync("downloadExcel", blend.BlendNo, document);
            else await ReportModule.InvokeVoidAsync("showPdf", document, kind == BlendReportKind.Canister ? "Canister Sheet" : "Blend Sheet");
        }
        catch (SqlException ex)
        {
            Logger.LogError(ex, "Unable to generate blend report for {CompanyId}", CompanyId);
            Fail("The report could not be generated. Please try again.");
        }
        catch (BlendNotInCompanyException ex)
        {
            Logger.LogWarning(ex, "Blend not in company {CompanyId}", CompanyId);
            Fail(ex.Message);
        }
        catch (EmptyBlendReportException ex)
        {
            Logger.LogInformation(ex, "No blend report data for {CompanyId}", CompanyId);
            Fail(ex.Message);
        }
        catch (ArgumentException ex)
        {
            Logger.LogError(ex, "Invalid blend report data for {CompanyId}", CompanyId);
            Fail("The report contains invalid or inconsistent data.");
        }
        catch (InvalidOperationException ex)
        {
            Logger.LogError(ex, "Unable to generate blend report for {CompanyId}", CompanyId);
            Fail("The report format is unavailable. Please try again.");
        }
        catch (JSException ex)
        {
            Logger.LogError(ex, "Unable to display blend report for {CompanyId}", CompanyId);
            Fail("The report could not be displayed. Check that your browser supports embedded PDFs and try again.");
        }
        finally { Busy = false; }
    }

    private async Task<WorkingCompany?> CheckContextAsync()
    {
        var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;
        var company = await GetCompanyAsync(user);
        if (company is null || company.Id != CompanyId || company.MappingId != MappingId)
        {
            CanView = CanPrint = false;
            Error = "The working company changed or is unavailable. Reload the page.";
            return null;
        }
        await LoadPermissionsAsync(user, company.Id);
        if (!CanView) { Error = "Your role no longer has access to Blend Reports."; return null; }
        return company;
    }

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
        CanView = CanPrint = false;
        if (user.IsInRole(BlendRoles.Admin)) { CanView = CanPrint = true; return; }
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
        CanPrint = keys.Contains("print", StringComparer.OrdinalIgnoreCase);
    }

    private enum DialogKind { None, Options }
    private sealed record WorkingCompany(Guid Id, string Name, int MappingId, string DateFormat);
}
