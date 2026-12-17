using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.MarketplaceQuoteModule.Core;

public static class ModuleConstants
{
    public static class Security
    {
        public static class Permissions
        {
            /// <summary>
            /// Read the seller's own quote requests through the marketplace quote API.
            /// </summary>
            public const string SellerQuotesRead = "seller:quotes:read";

            /// <summary>
            /// Change the seller's own quote requests through the marketplace quote API.
            /// </summary>
            public const string SellerQuotesUpdate = "seller:quotes:update";

            public static string[] AllPermissions { get; } = { SellerQuotesRead, SellerQuotesUpdate };
        }

        public static class Roles
        {
            public static readonly Role Operator = new()
            {
                Id = "vcmp-operator-role",
                Permissions = new[]
                {
                    QuoteModule.Core.ModuleConstants.Security.Permissions.Access,
                    QuoteModule.Core.ModuleConstants.Security.Permissions.Read,
                    QuoteModule.Core.ModuleConstants.Security.Permissions.Update,
                    Security.Permissions.SellerQuotesRead,
                    Security.Permissions.SellerQuotesUpdate,
                }
                .Select(x => new Permission { GroupName = "Quotes", Name = x })
                .ToList()
            };

            public static readonly Role VendorOwner = new()
            {
                Id = "vcmp-owner-role",
                Permissions = new[]
                {
                    Security.Permissions.SellerQuotesRead,
                    Security.Permissions.SellerQuotesUpdate,
                }
                .Select(x => new Permission { GroupName = "Quotes", Name = x })
                .ToList()
            };

            public static readonly Role VendorAdmin = new()
            {
                Id = "vcmp-admin-role",
                Permissions = new[]
                {
                    Security.Permissions.SellerQuotesRead,
                    Security.Permissions.SellerQuotesUpdate,
                }
                .Select(x => new Permission { GroupName = "Quotes", Name = x })
                .ToList()
            };

            public static Role[] AllRoles = { Operator, VendorOwner, VendorAdmin };

            /// <summary>
            /// Ids of the vendor roles. Vendors reach quotes only through the seller-scoped marketplace quote API.
            /// </summary>
            public static IReadOnlyList<string> VendorRoleIds { get; } = ["vcmp-owner-role", "vcmp-admin-role", "vcmp-agent-role"];

            /// <summary>
            /// Quote module permissions removed from the saved vendor roles on start: they reach every quote request
            /// in the marketplace. Earlier versions gave access, read and update to Vendor Owner and Vendor Admin.
            /// </summary>
            public static IReadOnlyList<string> RevokedVendorPermissions { get; } = [.. QuoteModule.Core.ModuleConstants.Security.Permissions.AllPermissions];
        }
    }

    public static class Settings
    {
        public static class General
        {
            public static SettingDescriptor QuoteSplitEnabled { get; } = new()
            {
                Name = "Quotes.SplitEnabled",
                GroupName = "Quotes|General",
                ValueType = SettingValueType.Boolean,
                DefaultValue = false,
            };

            public static IEnumerable<SettingDescriptor> AllGeneralSettings
            {
                get
                {
                    yield return QuoteSplitEnabled;
                }
            }
        }

        public static IEnumerable<SettingDescriptor> AllSettings
        {
            get
            {
                return General.AllGeneralSettings;
            }
        }
    }

    public static class StateMachineObjectType
    {
        public const string QuoteRequest = "VirtoCommerce.QuoteModule.Core.Models.QuoteRequest";
    }
}
