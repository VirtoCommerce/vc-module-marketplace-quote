using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.CartModule.Core.Model;
using VirtoCommerce.CoreModule.Core.Common;
using VirtoCommerce.MarketplaceQuoteModule.Core.Services;
using VirtoCommerce.MarketplaceQuoteModule.Data.Queries;
using VirtoCommerce.MarketplaceQuoteModule.Web.Authorization;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.QuoteModule.Core.Models;
using VirtoCommerce.QuoteModule.Core.Services;
using VirtoCommerce.ShippingModule.Core.Model;
using VirtoCommerce.ShippingModule.Core.Model.Search;
using VirtoCommerce.ShippingModule.Core.Services;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;
using Xunit;
using QuotePermissions = VirtoCommerce.QuoteModule.Core.ModuleConstants.Security.Permissions;
using Roles = VirtoCommerce.MarketplaceQuoteModule.Core.ModuleConstants.Security.Roles;
using SellerQuotePermissions = VirtoCommerce.MarketplaceQuoteModule.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.MarketplaceQuoteModule.Tests;

/// <summary>
/// Vendors reach quotes only through the seller-scoped marketplace quote API: vendor roles hold no Quote module permissions.
/// </summary>
[Trait("Category", "Unit")]
public class QuoteRightsTests
{
    private const string SellerA = "seller-a";
    private const string SellerB = "seller-b";
    private const string QuoteOfA = "quote-of-a";
    private const string StoreId = "store";
    private const string CustomPermission = "custom:permission";

    private readonly Mock<IQuoteRequestService> _quoteRequestService = new();
    private readonly Mock<ISellerQuoteRequestService> _sellerQuoteRequestService = new();
    private readonly Mock<IStoreService> _storeService = new();
    private readonly Mock<IShippingMethodsSearchService> _shippingMethodsSearchService = new();
    private readonly Mock<IQuoteConverter> _quoteConverter = new();

    public QuoteRightsTests()
    {
        _quoteRequestService.Setup(x => x.GetByIdsAsync(It.Is<string[]>(ids => ids.Contains(QuoteOfA))))
            .ReturnsAsync([new QuoteRequest { Id = QuoteOfA, StoreId = StoreId }]);
        _sellerQuoteRequestService.Setup(x => x.GetSellerIdAsync(QuoteOfA)).ReturnsAsync(SellerA);
        _storeService.Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync([new Store { Id = StoreId }]);
        _quoteConverter.Setup(x => x.ConvertToCart(It.IsAny<QuoteRequest>())).Returns(new ShoppingCart());
        _shippingMethodsSearchService.Setup(x => x.SearchAsync(It.IsAny<ShippingMethodsSearchCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync(new ShippingMethodsSearchResult { Results = [new FixedRateShippingMethod()] });
    }

    public static TheoryData<string> VendorRoleIds => new() { "vcmp-owner-role", "vcmp-admin-role", "vcmp-agent-role" };

    [Fact]
    public void VendorRoles_HaveSellerQuotePermissionsOnly()
    {
        // Arrange
        var roles = new[] { Roles.VendorOwner, Roles.VendorAdmin };

        // Act
        var permissions = roles.Select(role => role.Permissions.Select(x => x.Name).OrderBy(x => x).ToArray()).ToList();

        // Assert
        Assert.All(permissions, x => Assert.Equal([SellerQuotePermissions.SellerQuotesRead, SellerQuotePermissions.SellerQuotesUpdate], x));
    }

    [Fact]
    public void OperatorRole_KeepsQuotePermissionsAndGetsSellerQuotePermissions()
    {
        // Arrange
        var role = Roles.Operator;

        // Act
        var permissions = role.Permissions.Select(x => x.Name).ToList();

        // Assert
        Assert.Contains(QuotePermissions.Read, permissions);
        Assert.Contains(QuotePermissions.Update, permissions);
        Assert.Contains(SellerQuotePermissions.SellerQuotesRead, permissions);
        Assert.Contains(SellerQuotePermissions.SellerQuotesUpdate, permissions);
    }

    [Fact]
    public void VendorRoleIdsAndRevokedPermissions_CannotBeChanged()
    {
        // Arrange
        var lists = new[] { Roles.VendorRoleIds, Roles.RevokedVendorPermissions };

        // Act
        var writes = lists.Select(list => Record.Exception(() => ((IList<string>)list)[0] = CustomPermission)).ToList();

        // Assert
        Assert.All(writes, x => Assert.IsType<NotSupportedException>(x));
        Assert.Equal(["vcmp-owner-role", "vcmp-admin-role", "vcmp-agent-role"], Roles.VendorRoleIds);
        Assert.Equal(QuotePermissions.AllPermissions, Roles.RevokedVendorPermissions);
    }

    [Theory]
    [MemberData(nameof(VendorRoleIds))]
    public void SavedVendorRole_WithQuotePermissions_LosesThemAndKeepsTheRest(string roleId)
    {
        // Arrange
        var role = new Role { Id = roleId, Permissions = [Permission("seller:resources")] };
        var saved = QuotePermissions.AllPermissions.Append(CustomPermission).Select(Permission).ToList();
        var quoteRolePermissions = Roles.AllRoles.FirstOrDefault(x => x.Id == roleId)?.Permissions;

        // Act
        var permissions = ApplicationBuilderExtensions.GetPermissionsToSave(role, saved, quoteRolePermissions).Select(x => x.Name).ToList();

        // Assert
        Assert.DoesNotContain(permissions, x => QuotePermissions.AllPermissions.Contains(x));
        Assert.Contains(CustomPermission, permissions);
        Assert.Contains("seller:resources", permissions);
    }

    [Fact]
    public void SavedOperatorRole_KeepsQuotePermissions()
    {
        // Arrange
        var role = new Role { Id = Roles.Operator.Id, Permissions = [] };
        var saved = QuotePermissions.AllPermissions.Select(Permission).ToList();

        // Act
        var permissions = ApplicationBuilderExtensions.GetPermissionsToSave(role, saved, Roles.Operator.Permissions).Select(x => x.Name).ToList();

        // Assert
        Assert.All(QuotePermissions.AllPermissions, x => Assert.Contains(x, permissions));
        Assert.Contains(SellerQuotePermissions.SellerQuotesRead, permissions);
    }

    [Theory]
    [InlineData(SellerA)]
    [InlineData(null)]
    public async Task GetShipmentMethods_OwnQuoteOrOperator_ReturnsRates(string sellerId)
    {
        // Arrange
        var query = new GetQuoteShipmentMethodsQuery { Id = QuoteOfA, SellerId = sellerId };

        // Act
        var result = await Handler().Handle(query, CancellationToken.None);

        // Assert
        var method = Assert.Single(result);
        Assert.Equal("Fixed", method.ShipmentMethodCode);
        Assert.Equal(5, method.Price);
    }

    [Fact]
    public async Task GetShipmentMethods_AnotherSellerQuote_ReturnsNullWithoutLoadingIt()
    {
        // Arrange
        var query = new GetQuoteShipmentMethodsQuery { Id = QuoteOfA, SellerId = SellerB };

        // Act
        var result = await Handler().Handle(query, CancellationToken.None);

        // Assert
        Assert.Null(result);
        _quoteRequestService.Verify(x => x.GetByIdsAsync(It.IsAny<string[]>()), Times.Never);
    }

    private GetQuoteShipmentMethodsQueryHandler Handler() =>
        new(_quoteRequestService.Object, _sellerQuoteRequestService.Object, _storeService.Object, _shippingMethodsSearchService.Object, _quoteConverter.Object);

    private static Permission Permission(string name) => new() { GroupName = "Quotes", Name = name };

    private sealed class FixedRateShippingMethod : ShippingMethod
    {
        public FixedRateShippingMethod() : base("Fixed")
        {
        }

        public override IEnumerable<ShippingRate> CalculateRates(IEvaluationContext context) =>
            [new ShippingRate { Rate = 5, Currency = "USD", OptionName = "Ground", ShippingMethod = this }];
    }
}
