using src.Services.Email;

namespace src.Utils
{
    /// <summary>
    /// The mail one subscriber gets about one sale. Shared by the in-process announcer
    /// and the sales Lambda, so that both send the same thing.
    /// </summary>
    public static class SaleAnnouncement
    {
        public static EmailMessage Render(
            string email,
            string? locale,
            Guid unsubscribeToken,
            Guid productId,
            string? productName,
            decimal discountPercentage,
            string storefrontBaseUrl
        )
        {
            var storefront = storefrontBaseUrl.TrimEnd('/');

            return EmailTemplates.Sale(
                email,
                locale,
                productName ?? "A product",
                (int)Math.Round(PricingUtils.ClampPercentage(discountPercentage)),
                $"{storefront}/products/{productId}",
                $"{storefront}/subscriptions/unsubscribe?token={unsubscribeToken}"
            );
        }
    }
}
