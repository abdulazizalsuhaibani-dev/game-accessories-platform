import React from "react";
import { Link } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import { useStoreSettings } from "../../context/StoreSettings";
import { productName } from "../../utils/productText";
import PriceBlock from "../shared/PriceBlock";
import { isOnSale } from "../../utils/pricing";
import { Score } from "../shared/icons";

export default function Product({ product }) {
  const { t, locale } = useStoreSettings();
  // `sku === 0` missed a string "0", a null or an absent sku and called all three
  // in stock. Every other stock check in the app compares rather than identifies.
  const outOfStock = Number(product.sku) <= 0;
  const onSale = isOnSale(product);

  return (
    <Link
      to={`/products/${product.productId}`}
      className={`panel flex flex-col transition-colors hover:border-acid ${
        outOfStock ? "hover:border-line" : ""
      }`}
    >
      {/* Being unavailable today is no reason to hide what the product looks like —
          a customer may still want to browse it or come back for it. The image is
          dimmed and badged instead of replaced by an empty well. */}
      <ImageWell
        src={product.productImage}
        alt={productName(product, locale)}
        className="h-[180px] border-b border-line"
        imageClassName={outOfStock ? "opacity-35 grayscale" : ""}
      >
        {outOfStock ? (
          <span className="pointer-events-none absolute top-3 start-3 status-pill bg-magenta-fill text-white">
            {t("list.outOfStock")}
          </span>
        ) : null}
        {/* Opposite corner from the out-of-stock pill so the two can coexist, and
            `end` rather than `right` so it mirrors under RTL. */}
        {onSale ? (
          <span className="pointer-events-none absolute top-0 end-0 cut-tag cut-tag-end bg-acid text-void">
            <bdi dir="ltr">
            {t("list.saleBadge", {
              percent: Math.round(
                (1 - product.salePrice / product.productPrice) * 100
              ),
            })}
            </bdi>
          </span>
        ) : null}
      </ImageWell>

      <div className="flex flex-1 flex-col p-4">
        <div className="telemetry text-xs text-muted">
          {product.productColor || " "}
        </div>
        <div className="mb-4 mt-2 text-[15px] font-medium leading-snug text-ink">
          {productName(product, locale)}
        </div>

        <div className="mt-auto flex items-center justify-between border-t border-line pt-4">
          <PriceBlock
            product={product}
            className={`font-display text-xl font-semibold ${
              outOfStock ? "text-dim" : "text-acid"
            }`}
          />
          <span className="font-mono text-xs font-medium text-dim">
            <Score value={product.averageRating} />
          </span>
        </div>
      </div>
    </Link>
  );
}
