import React from "react";
import { Link } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import { useStoreSettings } from "../../context/StoreSettings";
import { productName } from "../../utils/productText";
import PriceBlock from "../shared/PriceBlock";

export default function WishListItem({ wishListItem, onRemove }) {
  const { t, locale } = useStoreSettings();

  return (
    <div className="panel relative flex flex-col transition-colors hover:border-acid">
      <button
        type="button"
        onClick={() => onRemove(wishListItem.productId)}
        className="absolute top-0 end-0 z-10 bg-line px-2.5 py-1.5 telemetry text-xs text-dim transition-colors hover:bg-magenta-fill hover:text-white"
      >
        {t("cart.remove")}
      </button>

      <Link to={`/products/${wishListItem.productId}`} className="flex flex-1 flex-col">
        <ImageWell
          src={wishListItem.productImage}
          alt={productName(wishListItem, locale)}
          className="h-[180px] border-b border-line"
        />
        <div className="flex flex-1 flex-col p-4">
          <div className="mb-4 text-[15px] font-medium leading-snug text-ink">
            {productName(wishListItem, locale)}
          </div>
          <div className="mt-auto border-t border-line pt-4">
            {/* the wishlist stores the whole product object, so the saved row is
                the product PriceBlock expects. Rows saved before sales existed
                carry no salePrice and fall back to the list price. */}
            <PriceBlock
              product={wishListItem}
              className="font-display text-xl font-semibold text-acid"
            />
          </div>
        </div>
      </Link>
    </div>
  );
}
