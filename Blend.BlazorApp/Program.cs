using System.Data;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components;
using Blend.BlazorApp.Services;
using Blend.BusinessService.BlendCreation;
using Blend.BusinessService.Brokers;
using Blend.BusinessService.Buyers;
using Blend.BusinessService.Contracts;
using Blend.BusinessService.Documents;
using Blend.BusinessService.GardenMarks;
using Blend.BusinessService.Grades;
using Blend.BusinessService.Purchases;
using Blend.BusinessService.Reports.Purchase;
using Blend.BusinessService.TeaStandards;
using Blend.DataService.BlendCreation;
using Blend.DataService.Brokers;
using Blend.DataService.Buyers;
using Blend.DataService.Contracts;
using Blend.DataService.Documents;
using Blend.DataService.GardenMarks;
using Blend.DataService.Grades;
using Blend.DataService.Mapping;
using Blend.DataService.Purchases;
using Blend.DataService.RejectLines;
using Blend.DataService.Reports.Purchase;
using Blend.DataService.TeaCollection;
using Blend.DataService.TeaStandards;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
AppDomain.CurrentDomain.SetData("DataDirectory", builder.Environment.ContentRootPath);
var identityConnectionString = builder.Configuration.GetConnectionString("BlendIdentity");
if (string.IsNullOrWhiteSpace(identityConnectionString))
{
    throw new InvalidOperationException("Configure ConnectionStrings:BlendIdentity before starting Blend.BlazorApp.");
}

builder.Services.AddDbContextFactory<BlendIdentityDbContext>(options => options.UseSqlServer(identityConnectionString));
builder.Services.AddHttpContextAccessor();
builder.Services.AddIdentityCore<BlendIdentityUser>(options =>
    {
        options.User.RequireUniqueEmail = false;
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<BlendIdentityRole>()
    .AddEntityFrameworkStores<BlendIdentityDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();
builder.Services.AddScoped<BlendUserClaimsPrincipalFactory>();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<BlendIdentityUser>>(
    services => services.GetRequiredService<BlendUserClaimsPrincipalFactory>());
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/";
    options.SlidingExpiration = true;
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("PasswordChangeComplete", policy =>
        policy.RequireClaim("blend:must-change-password", "false"));
    options.AddPolicy(BlendPermissions.ManageUsersPolicy, policy =>
        policy.RequireAssertion(context =>
            context.User.IsInRole(BlendRoles.Admin)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageUsers)));
    options.AddPolicy(BlendPermissions.ManageRolesPolicy, policy =>
        policy.RequireAssertion(context =>
            context.User.IsInRole(BlendRoles.Admin)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageRoles)));
    options.AddPolicy(BlendPermissions.ManageMenuItemsPolicy, policy =>
        policy.RequireAssertion(context =>
            context.User.IsInRole(BlendRoles.Admin)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageMenuItems)));
    options.AddPolicy(BlendPermissions.ManageAdministrationPolicy, policy =>
        policy.RequireAssertion(context =>
            context.User.IsInRole(BlendRoles.Admin)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageUsers)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageRoles)
            || context.User.HasClaim(BlendPermissions.ClaimType, BlendPermissions.ManageMenuItems)));
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddRazorPages();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddScoped<IUserAdministrationService, UserAdministrationService>();
builder.Services.AddScoped<IBrokerService, BrokerService>();
builder.Services.AddScoped<IBrokerDataService, BrokerDataService>();
builder.Services.AddScoped<IBuyerService, BuyerService>();
builder.Services.AddScoped<IBuyerDataService, BuyerDataService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IContractDataService, ContractDataService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IDocumentDataService, DocumentDataService>();
builder.Services.AddScoped<IGardenMarkService, GardenMarkService>();
builder.Services.AddScoped<IGardenMarkDataService, GardenMarkDataService>();
builder.Services.AddScoped<IGradeService, GradeService>();
builder.Services.AddScoped<IGradeDataService, GradeDataService>();
builder.Services.AddScoped<ITeaStandardService, TeaStandardService>();
builder.Services.AddScoped<ITeaStandardDataService, TeaStandardDataService>();
builder.Services.AddScoped<ITeaCollectionDataService, TeaCollectionDataService>();
builder.Services.AddScoped<Blend.BusinessService.TeaCollection.ITeaCollectionService, Blend.BusinessService.TeaCollection.TeaCollectionService>();
builder.Services.AddScoped<Blend.BusinessService.RejectLines.IRejectLineService, Blend.BusinessService.RejectLines.RejectLineService>();
builder.Services.AddScoped<IPurchaseService, PurchaseService>();
builder.Services.AddScoped<IBlendCreationService, BlendCreationService>();
builder.Services.AddScoped<IStoresInstructionService, StoresInstructionService>();
builder.Services.AddSingleton<StoresInstructionPdfService>();
builder.Services.AddScoped<IPurchaseUploadLogService, PurchaseUploadLogService>();
builder.Services.AddScoped<IPurchaseReportService, PurchaseReportService>();
builder.Services.AddScoped<IPurchaseReportDataService, PurchaseReportDataService>();
builder.Services.AddScoped<Blend.BusinessService.Reports.Blend.IBlendReportService, Blend.BusinessService.Reports.Blend.BlendReportService>();
builder.Services.AddScoped<Blend.DataService.Reports.Blend.IBlendReportDataService, Blend.DataService.Reports.Blend.BlendReportDataService>();
builder.Services.AddSingleton<BlendReportPdfService>();
builder.Services.AddSingleton<BlendReportExcelService>();
builder.Services.AddScoped<IBlendSheetReportService, BlendSheetReportService>();
builder.Services.AddScoped<IBlendExportDownloadService, BlendExportDownloadService>();
builder.Services.AddSingleton<SalesSummaryPdfService>();
builder.Services.AddScoped<SalesSummaryReportService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new SalesSummaryReportService(services.GetRequiredService<IPurchaseReportService>(),
        services.GetRequiredService<SalesSummaryPdfService>(), services.GetRequiredService<IHostEnvironment>(),
        () => new SqlConnection(connectionString));
});
builder.Services.AddScoped<ISalesSummaryReportService>(services => services.GetRequiredService<SalesSummaryReportService>());
builder.Services.AddSingleton<CanisterSheetPdfService>();
builder.Services.AddScoped<ICanisterSheetReportService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new CanisterSheetReportService(services.GetRequiredService<IPurchaseReportService>(),
        services.GetRequiredService<CanisterSheetPdfService>(), services.GetRequiredService<IHostEnvironment>(),
        () => new SqlConnection(connectionString));
});
builder.Services.AddSingleton<PurchaseSheetPdfService>();
builder.Services.AddSingleton<PurchaseSheetExcelService>();
builder.Services.AddScoped<IPurchaseSheetReportService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new PurchaseSheetReportService(services.GetRequiredService<IPurchaseReportService>(),
        services.GetRequiredService<PurchaseSheetPdfService>(), services.GetRequiredService<PurchaseSheetExcelService>(),
        services.GetRequiredService<IHostEnvironment>(), () => new SqlConnection(connectionString));
});
builder.Services.AddScoped<IPurchaseDataService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    }
    return new PurchaseDataService(services.GetRequiredService<IStoredProcedureMapper>(), () => new SqlConnection(connectionString));
});
builder.Services.AddScoped<IRejectLineDataService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new RejectLineDataService(services.GetRequiredService<IStoredProcedureMapper>(), () => new SqlConnection(connectionString));
});
builder.Services.AddScoped<IBlendCreationDataService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new BlendCreationDataService(services.GetRequiredService<IStoredProcedureMapper>(), () => new SqlConnection(connectionString));
});
builder.Services.AddScoped<IStoresInstructionDataService>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    return new StoresInstructionDataService(() => new SqlConnection(connectionString));
});
builder.Services.AddScoped<IStoredProcedureMapper>(services =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("BlendData");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Configure ConnectionStrings:BlendData before using business data services.");
    }

    return new DapperStoredProcedureMapper(() => new SqlConnection(connectionString));
});

var app = builder.Build();

app.UseExceptionHandler("/Error", createScopeForErrors: true);
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<BlendCompanyAccessMiddleware>();
app.UseMiddleware<BlendMenuItemAuthorizationMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

await BlendIdentityInitializer.InitializeAsync(app.Services, app.Configuration);

app.MapStaticAssets();
app.MapRazorPages();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
