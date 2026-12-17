using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.MarketplaceVendorModule.Core.Domains;
using VirtoCommerce.QuoteModule.Core.Models;

namespace VirtoCommerce.MarketplaceQuoteModule.Data.Queries;

/// <summary>
/// Shipment methods available for a quote request. A seller gets them only for its own quote requests.
/// </summary>
public class GetQuoteShipmentMethodsQuery : IQuery<ShipmentMethod[]>, IHasSellerId
{
    public string Id { get; set; }

    public string SellerId { get; set; }

    public string SellerName { get; set; }
}
