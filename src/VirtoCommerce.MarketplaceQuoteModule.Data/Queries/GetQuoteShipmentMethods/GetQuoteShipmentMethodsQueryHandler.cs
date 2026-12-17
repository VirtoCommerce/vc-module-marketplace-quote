using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.CartModule.Core.Model;
using VirtoCommerce.MarketplaceQuoteModule.Core.Services;
using VirtoCommerce.MarketplaceVendorModule.Core.Common;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.QuoteModule.Core.Models;
using VirtoCommerce.QuoteModule.Core.Services;
using VirtoCommerce.ShippingModule.Core.Model.Search;
using VirtoCommerce.ShippingModule.Core.Services;
using VirtoCommerce.StoreModule.Core.Services;
using ShipmentMethod = VirtoCommerce.QuoteModule.Core.Models.ShipmentMethod;

namespace VirtoCommerce.MarketplaceQuoteModule.Data.Queries;

/// <summary>
/// Calculates the shipment methods of a quote request the way the Quote module API does, for the seller's own quote requests only.
/// Returns null when the quote request or its store is not found, or the quote request belongs to another seller.
/// </summary>
public class GetQuoteShipmentMethodsQueryHandler : IQueryHandler<GetQuoteShipmentMethodsQuery, ShipmentMethod[]>
{
    private readonly IQuoteRequestService _quoteRequestService;
    private readonly ISellerQuoteRequestService _sellerQuoteRequestService;
    private readonly IStoreService _storeService;
    private readonly IShippingMethodsSearchService _shippingMethodsSearchService;
    private readonly IQuoteConverter _quoteConverter;

    public GetQuoteShipmentMethodsQueryHandler(
        IQuoteRequestService quoteRequestService,
        ISellerQuoteRequestService sellerQuoteRequestService,
        IStoreService storeService,
        IShippingMethodsSearchService shippingMethodsSearchService,
        IQuoteConverter quoteConverter)
    {
        _quoteRequestService = quoteRequestService;
        _sellerQuoteRequestService = sellerQuoteRequestService;
        _storeService = storeService;
        _shippingMethodsSearchService = shippingMethodsSearchService;
        _quoteConverter = quoteConverter;
    }

    public virtual async Task<ShipmentMethod[]> Handle(GetQuoteShipmentMethodsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrEmpty(request.Id))
        {
            return null;
        }

        // A seller gets shipment methods only for its own quote requests
        if (!string.IsNullOrEmpty(request.SellerId) && await _sellerQuoteRequestService.GetSellerIdAsync(request.Id) != request.SellerId)
        {
            return null;
        }

        var quote = (await _quoteRequestService.GetByIdsAsync(request.Id)).FirstOrDefault();
        if (quote == null)
        {
            return null;
        }

        var store = await _storeService.GetNoCloneAsync(quote.StoreId);
        if (store == null)
        {
            return null;
        }

        var evalContext = new ShippingEvaluationContext(_quoteConverter.ConvertToCart(quote));

        var searchCriteria = AbstractTypeFactory<ShippingMethodsSearchCriteria>.TryCreateInstance();
        searchCriteria.StoreId = quote.StoreId;
        searchCriteria.IsActive = true;
        searchCriteria.WithoutTransient = true;
        var storeShippingMethods = await _shippingMethodsSearchService.SearchAsync(searchCriteria);

        return storeShippingMethods.Results
            .SelectMany(x => x.CalculateRates(evalContext))
            .Select(x => new ShipmentMethod
            {
                Currency = x.Currency,
                Price = x.Rate,
                OptionName = x.OptionName,
                ShipmentMethodCode = x.ShippingMethod.Code,
                TypeName = x.ShippingMethod.TypeName,
                LogoUrl = x.ShippingMethod.LogoUrl,
            })
            .ToArray();
    }
}
