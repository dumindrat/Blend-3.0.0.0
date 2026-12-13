using System.Security.Claims;
using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Components.Layout;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class MainLayoutTests
{
    [TestMethod]
    public void AuthenticatedUserAppearsInTopbar()
    {
        using var context = new Bunit.TestContext();
        context.Services.AddSingleton<IDbContextFactory<BlendIdentityDbContext>>(new TestDatabaseFactory());
        var authorization = context.AddTestAuthorization();
        authorization.SetAuthorized("test-user");

        var layout = context.RenderComponent<MainLayout>();
        var profile = layout.Find(".topbar details.profile-menu");
        Assert.IsFalse(profile.HasAttribute("open"));
        Assert.AreEqual("User profile menu", profile.QuerySelector("summary")!.GetAttribute("aria-label"));
        Assert.AreEqual("test-user", profile.QuerySelector(".profile-menu__identity strong")!.TextContent);
        Assert.AreEqual("Working company", profile.QuerySelector("a[href='/Account/WorkingCompany']")!.GetAttribute("data-account-popup"));
        Assert.AreEqual("Change password", profile.QuerySelector("a[href='/Account/ChangePassword']")!.GetAttribute("data-account-popup"));
        Assert.AreEqual("true", profile.QuerySelector(".profile-menu__disabled")!.GetAttribute("aria-disabled"));
        Assert.IsNotNull(profile.QuerySelector("button[data-profile-signout]"));
        Assert.IsNotNull(layout.Find("#logout-confirmation form[method='post'][action='/Account/Logout']"));
        Assert.AreEqual(0, layout.FindAll(".sidebar a[href='/Account/WorkingCompany'], .sidebar a[href='/Account/ChangePassword']").Count);
    }

    [TestMethod]
    public void AnonymousUserDoesNotAppearInTopbar()
    {
        using var context = new Bunit.TestContext();
        context.Services.AddSingleton<IDbContextFactory<BlendIdentityDbContext>>(new TestDatabaseFactory());
        context.AddTestAuthorization().SetNotAuthorized();

        var layout = context.RenderComponent<MainLayout>();

        Assert.AreEqual(0, layout.FindAll(".profile-menu").Count);
    }

    [TestMethod]
    public void UserSeesOnlyAssignedMenuItemsInWorkingCompany()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.AreEqual(1, layout.FindAll("a[href='/Brokers']").Count);
        Assert.AreEqual(0, layout.FindAll("a[href='/Buyers']").Count);
        Assert.AreEqual(0, layout.FindAll("a[href='/OtherCompany']").Count);
    }

    [TestMethod]
    public void SidebarLinksAndGroupsHaveDecorativeIconsIncludingCustomItems()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize(admin: true);
        fixture.SetPolicies(BlendPermissions.ManageAdministrationPolicy, BlendPermissions.ManageUsersPolicy, BlendPermissions.ManageRolesPolicy, BlendPermissions.ManageMenuItemsPolicy);
        var layout = fixture.Context.RenderComponent<MainLayout>();
        foreach (var link in layout.FindAll(".side-nav a.nav-link"))
        {
            var icon = link.QuerySelector(".nav-icon[aria-hidden='true'] svg path");
            Assert.IsNotNull(icon, $"Missing icon for {link.TextContent}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(icon.GetAttribute("d")));
        }
        foreach (var summary in layout.FindAll(".sidebar-menu-summary"))
            Assert.IsNotNull(summary.QuerySelector(".nav-icon[aria-hidden='true'] svg"));
        var brokers = layout.Find("a[href='/Brokers'] svg path").GetAttribute("d");
        Assert.AreNotEqual(brokers, layout.Find("a[href='/Buyers'] svg path").GetAttribute("d"));
        Assert.AreNotEqual(brokers, layout.Find("a[href='/Orders'] svg path").GetAttribute("d"));
    }

    [TestMethod]
    public void UserWithoutAssignedMenuSeesNoBusinessMenuItems()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("unassigned-role");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.AreEqual(0, layout.FindAll(".module-nav-group a").Count);
        Assert.AreEqual(0, layout.FindAll("a[href='/Brokers'], a[href='/Buyers']").Count);
    }

    [TestMethod]
    public void PurchaseReportsAppearsUnderReportOnlyForAssignedRole()
    {
        using var assigned = new MenuFixture();
        assigned.Authorize("role-1");
        var layout = assigned.Context.RenderComponent<MainLayout>();
        var group = layout.FindAll(".module-nav-group").Single(element => element.QuerySelector("a[href='/Reports/Purchase']") is not null);
        Assert.AreEqual("Report", group.QuerySelector(".menu-group-caption")!.TextContent.Trim());

        using var unassigned = new MenuFixture();
        unassigned.Authorize("role-2");
        var unassignedLayout = unassigned.Context.RenderComponent<MainLayout>();
        Assert.AreEqual(0, unassignedLayout.FindAll("a[href='/Reports/Purchase']").Count);
    }

    [TestMethod]
    public void LineRejectShortAppearsOnlyForAssignedRoleWithItsOwnIcon()
    {
        using var assigned = new MenuFixture();
        assigned.Authorize("role-1");
        var layout = assigned.Context.RenderComponent<MainLayout>();
        var link = layout.Find("a[href='/Operations/LineRejectShort']");
        Assert.AreEqual("Line Reject & Short", link.TextContent.Trim());
        Assert.AreNotEqual(layout.Find("a[href='/Operations/Blend'] svg path").GetAttribute("d"), link.QuerySelector("svg path")!.GetAttribute("d"));

        using var unassigned = new MenuFixture();
        unassigned.Authorize("role-2");
        Assert.AreEqual(0, unassigned.Context.RenderComponent<MainLayout>().FindAll("a[href='/Operations/LineRejectShort']").Count);
    }

    [TestMethod]
    public void LineRejectShortUsesScrollableListShell()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        fixture.Context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/Operations/LineRejectShort");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.IsNotNull(layout.Find(".main-shell.list-page-shell > main.content-area.list-page-content"));
    }

    [TestMethod]
    public void OperationsMenuShowsPurchaseThenBuyerContractsThenBlend()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        var layout = fixture.Context.RenderComponent<MainLayout>();
        var paths = layout.FindAll(".module-nav-group a")
            .Select(link => link.GetAttribute("href"))
            .Where(path => path is "/Operations/Purchase" or "/BuyerContracts" or "/Operations/Blend")
            .ToArray();

        CollectionAssert.AreEqual(new[] { "/Operations/Purchase", "/BuyerContracts", "/Operations/Blend" }, paths);
    }

    [TestMethod]
    public void MultipleRolesShowUnionOfAssignedMenuItems()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1", "role-2");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.AreEqual(1, layout.FindAll("a[href='/Brokers']").Count);
        Assert.AreEqual(1, layout.FindAll("a[href='/Buyers']").Count);
    }

    [TestMethod]
    public void UserWithoutWorkingCompanySeesNoBusinessMenuItems()
    {
        using var context = new Bunit.TestContext();
        context.Services.AddSingleton<IDbContextFactory<BlendIdentityDbContext>>(new TestDatabaseFactory());
        var authorization = context.AddTestAuthorization();
        authorization.SetAuthorized("test-user");
        authorization.SetClaims(new Claim(BlendClaims.RoleId, "role-1"));
        var layout = context.RenderComponent<MainLayout>();

        Assert.AreEqual(0, layout.FindAll(".module-nav-group a").Count);
        Assert.AreEqual(0, layout.FindAll("a[href='/Brokers'], a[href='/Buyers']").Count);
    }

    [TestMethod]
    public void ActiveAssignedMenuIsHighlighted()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        fixture.Context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/Brokers");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.IsTrue(layout.Find("a[href='/Brokers']").ClassList.Contains("active"));
        Assert.IsFalse(layout.Find("a[href='/']").ClassList.Contains("active"));
        Assert.IsTrue(layout.Find("details.sidebar-menu-group").HasAttribute("open"));
    }

    [TestMethod]
    public void MasterDataGroupContainsOnlyAuthorizedItemsAndStartsCollapsed()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        var layout = fixture.Context.RenderComponent<MainLayout>();
        var group = layout.Find("details.sidebar-menu-group");

        Assert.IsFalse(group.HasAttribute("open"));
        Assert.AreEqual("Master data", group.QuerySelector("summary span:nth-child(2)")!.TextContent.Trim());
        Assert.AreEqual(1, group.QuerySelectorAll("a[href='/Brokers']").Length);
        Assert.AreEqual(1, group.QuerySelectorAll("a[href='/TeaStandards']").Length);
        Assert.AreEqual(0, group.QuerySelectorAll("a[href='/Buyers'], a[href='/DocumentNumbers']").Length);
        Assert.AreEqual(0, group.QuerySelectorAll("a[href='/Orders']").Length);
        Assert.AreEqual(1, layout.FindAll(".module-nav-group a[href='/Orders']").Count);
    }

    [TestMethod]
    public void MasterDataGroupsRemainScopedToTheirModules()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize(admin: true);
        var layout = fixture.Context.RenderComponent<MainLayout>();
        var blend = layout.Find("[data-module-group][data-module-id='1'] details.sidebar-menu-group");
        var stores = layout.Find("[data-module-group][data-module-id='3'] details.sidebar-menu-group");

        Assert.AreEqual(1, blend.QuerySelectorAll("a[href='/Brokers']").Length);
        Assert.AreEqual(1, blend.QuerySelectorAll("a[href='/Buyers']").Length);
        Assert.AreEqual(1, blend.QuerySelectorAll("a[href='/TeaStandards']").Length);
        Assert.AreEqual(0, blend.QuerySelectorAll("a[href='/DocumentNumbers']").Length);
        Assert.AreEqual(1, stores.QuerySelectorAll("a[href='/DocumentNumbers'][data-module-id='3']").Length);
    }

    [TestMethod]
    public void AdministrationGroupShowsOnlyGrantedLinks()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        fixture.SetPolicies(BlendPermissions.ManageAdministrationPolicy, BlendPermissions.ManageUsersPolicy);
        var layout = fixture.Context.RenderComponent<MainLayout>();
        var group = layout.Find("details.administration-menu-group");

        Assert.IsFalse(group.HasAttribute("open"));
        Assert.AreEqual("Administration", group.QuerySelector("summary span:nth-child(2)")!.TextContent.Trim());
        Assert.AreEqual(1, group.QuerySelectorAll("a[href='/Admin/Users']").Length);
        Assert.AreEqual(0, group.QuerySelectorAll("a[href='/Admin/Roles'], a[href='/Admin/MenuItems'], a[href='/Admin/Companies']").Length);
        Assert.IsFalse(group.HasAttribute("data-module-id"));
    }

    [TestMethod]
    public void AdministratorSeesAllAdministrationLinksAndActiveGroupIsOpen()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize(admin: true);
        fixture.SetPolicies(BlendPermissions.ManageAdministrationPolicy, BlendPermissions.ManageUsersPolicy, BlendPermissions.ManageRolesPolicy, BlendPermissions.ManageMenuItemsPolicy);
        fixture.Context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/Admin/Roles");
        var layout = fixture.Context.RenderComponent<MainLayout>();
        var group = layout.Find("details.administration-menu-group");

        Assert.IsTrue(group.HasAttribute("open"));
        Assert.AreEqual(4, group.QuerySelectorAll("a").Length);
        Assert.IsTrue(group.QuerySelector("a[href='/Admin/Roles']")!.ClassList.Contains("active"));
    }

    [TestMethod]
    public void AdministrationGroupIsHiddenWithoutPermissions()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize("role-1");
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.AreEqual(0, layout.FindAll("details.administration-menu-group").Count);
    }

    [TestMethod]
    public void PlatformAdminSeesAllWorkingCompanyMenuItemsWithoutAssignments()
    {
        using var fixture = new MenuFixture();
        fixture.Authorize(admin: true);
        var layout = fixture.Context.RenderComponent<MainLayout>();

        Assert.AreEqual(1, layout.FindAll("a[href='/Brokers']").Count);
        Assert.AreEqual(1, layout.FindAll("a[href='/Buyers']").Count);
        Assert.AreEqual(0, layout.FindAll("a[href='/OtherCompany']").Count);
    }

    private sealed class MenuFixture : IDisposable
    {
        private readonly Guid _companyId;
        private readonly TestAuthorizationContext _authorization;
        public Bunit.TestContext Context { get; } = new();

        public MenuFixture()
        {
            var factory = new TestDatabaseFactory();
            var company = TestData.Company();
            var otherCompany = TestData.Company(2);
            _companyId = company.Id;
            using var database = factory.CreateDbContext();
            database.Companies.AddRange(company, otherCompany);
            database.Modules.AddRange(
                new BlendModule { Id = 1, CompanyId = company.Id, Name = "Blend" },
                new BlendModule { Id = 2, CompanyId = otherCompany.Id, Name = "Other" },
                new BlendModule { Id = 3, CompanyId = company.Id, Name = "Stores" });
            database.Roles.AddRange(
                new BlendIdentityRole("role-1", "Role 1", company.Id) { Id = "role-1" },
                new BlendIdentityRole("role-2", "Role 2", company.Id) { Id = "role-2" },
                new BlendIdentityRole("other-role", "Other role", otherCompany.Id) { Id = "other-role" });
            database.MenuItems.AddRange(
                new BlendMenuItem { Id = 1, CompanyId = company.Id, ModuleId = 1, Name = "Brokers", Path = "/Brokers" },
                new BlendMenuItem { Id = 2, CompanyId = company.Id, ModuleId = 1, Name = "Buyers", Path = "/Buyers" },
                new BlendMenuItem { Id = 3, CompanyId = otherCompany.Id, ModuleId = 2, Name = "Other", Path = "/OtherCompany" },
                new BlendMenuItem { Id = 4, CompanyId = company.Id, ModuleId = 1, Name = "Tea Standards", Path = "/TeaStandards", GroupName = "Directory" },
                new BlendMenuItem { Id = 5, CompanyId = company.Id, ModuleId = 3, Name = "Document Numbers", Path = "/DocumentNumbers" },
                new BlendMenuItem { Id = 6, CompanyId = company.Id, ModuleId = 1, Name = "Orders", Path = "/Orders", GroupName = "Master data" },
                new BlendMenuItem { Id = 7, CompanyId = company.Id, ModuleId = 1, Name = "Purchase Reports", Path = "/Reports/Purchase", GroupName = "Report" },
                new BlendMenuItem { Id = 8, CompanyId = company.Id, ModuleId = 1, Name = "Create Purchase", Path = "/Operations/Purchase", SortOrder = 1 },
                new BlendMenuItem { Id = 9, CompanyId = company.Id, ModuleId = 1, Name = "Buyer Contracts", Path = "/BuyerContracts", SortOrder = 44 },
                new BlendMenuItem { Id = 10, CompanyId = company.Id, ModuleId = 1, Name = "Create Blend", Path = "/Operations/Blend", SortOrder = 51 },
                new BlendMenuItem { Id = 11, CompanyId = company.Id, ModuleId = 1, Name = "Line Reject & Short", Path = "/Operations/LineRejectShort", SortOrder = 52 });
            database.MenuItemRoles.AddRange(
                new BlendMenuItemRole { MenuItemId = 8, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 9, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 10, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 11, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 1, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 2, RoleId = "role-2" },
                new BlendMenuItemRole { MenuItemId = 3, RoleId = "other-role" },
                new BlendMenuItemRole { MenuItemId = 4, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 5, RoleId = "role-2" },
                new BlendMenuItemRole { MenuItemId = 6, RoleId = "role-1" },
                new BlendMenuItemRole { MenuItemId = 7, RoleId = "role-1" });
            database.SaveChanges();
            Context.Services.AddSingleton<IDbContextFactory<BlendIdentityDbContext>>(factory);
            _authorization = Context.AddTestAuthorization();
        }

        public void Authorize(params string[] roles) => Authorize(false, roles);

        public void SetPolicies(params string[] policies) => _authorization.SetPolicies(policies);

        public void Authorize(bool admin, params string[] roles)
        {
            _authorization.SetAuthorized("test-user");
            if (admin) _authorization.SetRoles(BlendRoles.Admin);
            _authorization.SetClaims([new Claim(BlendClaims.CompanyId, _companyId.ToString()), .. roles.Select(role => new Claim(BlendClaims.RoleId, role))]);
        }

        public void Dispose() => Context.Dispose();
    }
}
