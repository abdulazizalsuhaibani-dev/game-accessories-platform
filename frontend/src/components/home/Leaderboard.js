import React from "react";
import { Link } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import { useStoreSettings } from "../../context/StoreSettings";
import { productName } from "../../utils/productText";
import PriceBlock from "../shared/PriceBlock";
import { ArrowNext, Score } from "../shared/icons";

/**
 * The top four products, ranked. First place gets the big card and the acid tab;
 * the other three are a list beside it, so the order can be read at a glance.
 */
export default function Leaderboard({ products, loading }) {
  const { t, num, locale } = useStoreSettings();
  const [first, ...rest] = products;

  const rank = (place) => (
    <span
      className={`absolute top-0 start-0 z-10 cut-tag ${
        place === 1 ? "bg-acid text-void" : "bg-line text-ink"
      }`}
    >
      {num(place)}
    </span>
  );

  return (
    <section className="border-b border-line px-6 py-10 sm:px-11">
      <div className="mb-6 flex items-baseline justify-between gap-4">
        <h2 className="m-0 font-display text-2xl font-semibold text-ink">{t("best.title")}</h2>
        <Link to="/products" className="link-more">
          {t("best.seeAll")} <ArrowNext />
        </Link>
      </div>

      {loading ? (
        <div className="grid gap-4 lg:grid-cols-2" aria-hidden="true">
          <div className="panel h-[480px]" />
          <div className="grid gap-4">
            {[2, 3, 4].map((place) => (
              <div key={place} className="panel min-h-[136px]" />
            ))}
          </div>
        </div>
      ) : (
        <div className="grid gap-4 lg:grid-cols-2">
          <Link
            to={`/products/${first.productId}`}
            className="panel relative flex flex-col transition-colors hover:border-acid"
          >
            {rank(1)}
            <ImageWell
              src={first.productImage}
              alt={productName(first, locale)}
              className="min-h-[280px] flex-1 border-b border-line lg:min-h-[340px]"
              imageClassName="absolute inset-0 !p-8"
            />
            <div className="p-6">
              <div className="font-display text-2xl font-semibold leading-snug text-ink">
                {productName(first, locale)}
              </div>
              <div className="mt-4 flex items-center justify-between gap-4">
                <PriceBlock
                  product={first}
                  className="font-display text-[28px] font-semibold text-acid"
                />
                <span className="font-mono text-sm text-dim">
                  <Score value={first.averageRating} />
                </span>
              </div>
            </div>
          </Link>

          <div className="grid gap-4">
            {rest.map((product, index) => (
              <Link
                key={product.productId}
                to={`/products/${product.productId}`}
                className="panel relative flex min-w-0 transition-colors hover:border-acid"
              >
                {rank(index + 2)}
                <ImageWell
                  src={product.productImage}
                  alt=""
                  className="min-h-[136px] w-32 flex-none border-e border-line sm:w-44"
                  imageClassName="absolute inset-0"
                />
                <div className="flex min-w-0 flex-1 flex-col justify-center gap-3 p-4 sm:p-6">
                  <div className="line-clamp-2 text-[15px] font-medium leading-snug text-ink">
                    {productName(product, locale)}
                  </div>
                  <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
                    <PriceBlock
                      product={product}
                      className="font-display text-xl font-semibold text-acid"
                    />
                    <span className="font-mono text-xs text-dim">
                      <Score value={product.averageRating} />
                    </span>
                  </div>
                </div>
              </Link>
            ))}
          </div>
        </div>
      )}
    </section>
  );
}
