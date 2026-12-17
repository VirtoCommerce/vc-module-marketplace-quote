using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.Platform.Core.Security;
using VcmpQuoteModule = VirtoCommerce.MarketplaceQuoteModule.Core;
using VendorModule = VirtoCommerce.MarketplaceVendorModule.Core;

namespace VirtoCommerce.MarketplaceQuoteModule.Web.Authorization;

public static class ApplicationBuilderExtensions
{
    public static IApplicationBuilder UseModuleAuthorization(this IApplicationBuilder appBuilder)
    {
        using var serviceScope = appBuilder.ApplicationServices.CreateScope();

        var permissionsRegistrar = appBuilder.ApplicationServices.GetRequiredService<IPermissionsRegistrar>();
        permissionsRegistrar.RegisterPermissions(VcmpQuoteModule.ModuleConstants.Security.Permissions.AllPermissions
            .Select(x => new Permission { GroupName = "Quotes", Name = x })
            .ToArray());

        var roleManager = serviceScope.ServiceProvider.GetRequiredService<RoleManager<Role>>();
        SavePredefinedRolesAsync(roleManager).GetAwaiter().GetResult();

        return appBuilder;
    }

    private static async Task SavePredefinedRolesAsync(RoleManager<Role> roleManager)
    {
        foreach (var vendorModuleRole in VendorModule.ModuleConstants.Security.Roles.AllRoles)
        {
            var existingVendorModuleRole = await roleManager.FindByIdAsync(vendorModuleRole.Id);
            var quoteModuleRole = VcmpQuoteModule.ModuleConstants.Security.Roles.AllRoles.Where(x => x.Id == vendorModuleRole.Id).FirstOrDefault();

            vendorModuleRole.Permissions = GetPermissionsToSave(vendorModuleRole, existingVendorModuleRole?.Permissions, quoteModuleRole?.Permissions);

            if (existingVendorModuleRole != null)
            {
                await roleManager.UpdateAsync(vendorModuleRole);
            }
            else
            {
                await roleManager.CreateAsync(vendorModuleRole);
            }
        }
    }

    /// <summary>
    /// Permissions of a predefined marketplace role to save: the saved permissions, the vendor module ones and the quote module ones,
    /// without the quote module permissions revoked from the vendor roles.
    /// </summary>
    public static IList<Permission> GetPermissionsToSave(Role role, IEnumerable<Permission> savedPermissions, IEnumerable<Permission> quotePermissions)
    {
        var permissions = (savedPermissions ?? [])
            .Concat(role.Permissions ?? [])
            .Concat(quotePermissions ?? [])
            .Distinct();

        if (VcmpQuoteModule.ModuleConstants.Security.Roles.VendorRoleIds.Contains(role.Id))
        {
            var revokedPermissions = VcmpQuoteModule.ModuleConstants.Security.Roles.RevokedVendorPermissions ?? [];
            permissions = permissions.Where(x => !revokedPermissions.Contains(x.Name));
        }

        return permissions.ToList();
    }
}
