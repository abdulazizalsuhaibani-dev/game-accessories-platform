import React, { useState } from "react";
import { useNavigate } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import Reviews from "./Reviews";
import ReviewForm from "../forms/ReviewForm";
import { useStoreSettings } from "../../context/StoreSettings";
import { productName, productDescription } from "../../utils/productText";
import PriceBlock from "../shared/PriceBlock";
import RestockNotify from "./RestockNotify";
import { Heart, HeartFilled, Minus, Plus, Score } from "../shared/icons";

const TABS = ["specs", "reviews", "shipping"];

export default function ProductDetailsCard(prop) {
  const {
    product,
    wishList,
    setWishList,
    setWishListCount,
    cart,
    setCart,
    userData,
    isAuthenticated,
    setSnackBarMessage,
    setOpenSuccessSnackBar,
    setOpenErrorSnackBar,
  } = prop;
  const { t, num, locale } = useStoreSettings();
  const navigate = useNavigate();

  const [quantity, setQuantity] = useState(1);
  const [tab, setTab] = useState("specs");

  const inStock = product.sku > 0;
  const saved = wishList.some((item) => item.productId === product.productId);

  function handleToggleWishList() {
    const updated = saved
      ? wishList.filter((item) => item.productId !== product.productId)
      : [...wishList, product];
    localStorage.setItem("wishList", JSON.stringify(updated));
    setWishList(updated);
    setWishListCount(updated.length);
    setSnackBarMessage(t(saved ? "detail.removedFromWishlist" : "detail.addedToWishlist"));
    setOpenSuccessSnackBar(true);
  }

  function buildCartLine(count) {
    return {
      product,
      productId: product.productId,
      quantity: count,
      sku: product.sku,
    };
  }

  function handleAddToCart() {
    const existing = cart.find((item) => item.product.productId === product.productId);
    const updatedCart = existing
      ? cart.map((item) =>
          item.product.productId === product.productId
            ? { ...item, quantity: item.quantity + quantity }
            : item
        )
      : [...cart, buildCartLine(quantity)];

    localStorage.setItem("cart", JSON.stringify(updatedCart));
    setCart(updatedCart);
    setSnackBarMessage(t("detail.addedToCart"));
    setOpenSuccessSnackBar(true);
  }

  function handleBuyNow() {
    const line = [buildCartLine(quantity)];
    localStorage.setItem("cart", JSON.stringify(line));
    setCart(line);
    navigate("/checkout");
  }

  const specTiles = [
    { value: num(product.sku ?? 0), label: t("detail.sku") },
    {
      value: num(Number(product.averageRating || 0).toFixed(1)),
      label: t("detail.rating"),
    },
  ];

  return (
    <div className="grid border-b border-line lg:grid-cols-[1.1fr_1fr]">
      <div className="flex flex-col gap-3 border-line p-7 lg:border-e">
        {/* Capped rather than stretched: catalogue titles vary wildly in
            length, and letting the well match the info column would blow the
            product photo up to full-page height. */}
        <ImageWell
          src={product.productImage}
          alt={productName(product, locale)}
          className="h-[340px] lg:h-[460px]"
        />
        {/* The catalogue exposes a single image per product; the strip below
            renders only when a product carries more than one. */}
        {Array.isArray(product.images) && product.images.length > 1 ? (
          <div className="grid grid-cols-4 gap-3">
            {product.images.slice(0, 4).map((image, index) => (
              <ImageWell
                key={image}
                src={image}
                alt=""
                className={`h-[84px] border ${index === 0 ? "border-acid" : "border-line"}`}
              />
            ))}
          </div>
        ) : null}
      </div>

      <div className="flex flex-col gap-5 p-6 pb-9 sm:p-8">
        <div className="flex flex-wrap items-center gap-2">
          {product.sku > 0 && product.sku <= 10 ? (
            <span className="bg-magenta-fill px-2.5 py-1.5 font-mono text-xs font-medium text-white">
              {t("admin.lowStock")}
            </span>
          ) : null}
          <span className="telemetry text-xs text-dim">
            {product.subCategoryName || t("list.title")}
          </span>
        </div>

        <h1 className="m-0 font-display text-[32px] font-semibold leading-tight text-ink sm:text-4xl">
          {productName(product, locale)}
        </h1>

        <div className="flex flex-wrap items-baseline gap-3">
          <PriceBlock
            product={product}
            className="font-display text-[32px] font-semibold leading-none text-acid"
            strikeClassName="font-mono text-base font-medium text-dim"
          />
          <span className="ms-auto font-mono text-xs font-medium text-dim">
            <Score value={product.averageRating} />
          </span>
        </div>

        <div className="grid grid-cols-2 gap-px border border-line bg-line">
          {specTiles.map((tile) => (
            <div key={tile.label} className="bg-panel p-4">
              <div className="font-display text-xl font-semibold leading-none text-ink">
                {tile.value}
              </div>
              <div className="mt-2 telemetry text-xs text-muted">{tile.label}</div>
            </div>
          ))}
        </div>

        {product.productColor ? (
          <div>
            <div className="mb-2 telemetry text-xs text-dim">{t("detail.color")}</div>
            <span
              className="block h-9 w-9 border border-acid"
              style={{ background: product.productColor }}
              title={product.productColor}
            />
          </div>
        ) : null}

        {inStock ? (
          <>
            <div className="flex flex-wrap items-center gap-3">
              <div className="flex h-12 border border-edge">
                <button
                  type="button"
                  onClick={() => setQuantity((current) => Math.max(1, current - 1))}
                  aria-label={t("cart.decrease")}
                  className="flex w-11 items-center justify-center text-dim transition-colors hover:text-acid"
                >
                  <Minus />
                </button>
                <span className="flex w-12 items-center justify-center border-x border-edge font-mono text-[15px] font-medium text-ink">
                  {num(quantity)}
                </span>
                <button
                  type="button"
                  onClick={() => setQuantity((current) => Math.min(product.sku, current + 1))}
                  aria-label={t("cart.increase")}
                  className="flex w-11 items-center justify-center text-dim transition-colors hover:text-acid"
                >
                  <Plus />
                </button>
              </div>

              <button type="button" onClick={handleAddToCart} className="h-12 flex-1 btn-acid">
                {t("detail.addToCart")}
              </button>

              <button
                type="button"
                onClick={handleToggleWishList}
                aria-label={t("nav.wishlist")}
                aria-pressed={saved}
                className={`flex h-12 w-12 flex-none items-center justify-center border text-base transition-colors ${
                  saved ? "border-acid text-acid" : "border-edge text-ink hover:border-acid"
                }`}
              >
                {saved ? <HeartFilled /> : <Heart />}
              </button>
            </div>

            <button type="button" onClick={handleBuyNow} className="h-12 btn-ghost">
              {t("detail.buyNow")}
            </button>

            <div className="flex items-center gap-2 telemetry text-xs text-dim">
              <span className="h-2 w-2 flex-none bg-acid" aria-hidden="true" />
              {product.sku <= 10
                ? t("detail.stockLeft", { count: product.sku })
                : t("detail.inStock")}
            </div>
          </>
        ) : (
          <>
            <div className="flex items-center gap-2 border border-magenta p-4 telemetry text-xs text-magenta">
              <span className="h-2 w-2 flex-none bg-magenta" aria-hidden="true" />
              {t("detail.outOfStock")}
            </div>
            {/* the moment a customer wanted to buy and could not is exactly when
                a restock alert is worth offering */}
            <RestockNotify productId={product.productId} />
          </>
        )}

        <div className="flex flex-col gap-3 border-t border-line pt-5">
          <div className="flex gap-6" role="tablist">
            {TABS.map((name) => (
              <button
                key={name}
                type="button"
                role="tab"
                aria-selected={tab === name}
                onClick={() => setTab(name)}
                className={`pb-2 telemetry text-xs transition-colors ${
                  tab === name
                    ? "border-b-2 border-acid text-ink"
                    : "border-b-2 border-transparent text-muted hover:text-dim"
                }`}
              >
                {t(`detail.${name}`)}
              </button>
            ))}
          </div>

          <div role="tabpanel">
            {tab === "specs" ? (
              <p className="m-0 text-sm leading-relaxed text-dim">
                {productDescription(product, locale) || "—"}
              </p>
            ) : null}

            {tab === "shipping" ? (
              <p className="m-0 text-sm leading-relaxed text-dim">{t("detail.shippingCopy")}</p>
            ) : null}

            {tab === "reviews" ? (
              <div className="flex flex-col gap-5">
                {isAuthenticated ? (
                  <ReviewForm
                    userId={userData.userId}
                    productId={product.productId}
                    setSnackBarMessage={setSnackBarMessage}
                    setOpenSuccessSnackBar={setOpenSuccessSnackBar}
                    setOpenErrorSnackBar={setOpenErrorSnackBar}
                  />
                ) : (
                  <p className="m-0 font-mono text-xs text-muted">{t("detail.mustLogin")}</p>
                )}
                <Reviews
                  productId={product.productId}
                  setSnackBarMessage={setSnackBarMessage}
                  setOpenErrorSnackBar={setOpenErrorSnackBar}
                />
              </div>
            ) : null}
          </div>
        </div>
      </div>
    </div>
  );
}
