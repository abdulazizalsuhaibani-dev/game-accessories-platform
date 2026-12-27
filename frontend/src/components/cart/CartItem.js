import React from "react";
import { Link } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import { Minus, Plus } from "../shared/icons";
import { useStoreSettings } from "../../context/StoreSettings";
import { productName } from "../../utils/productText";
import Money from "../shared/Money";
import { effectivePrice, isOnSale } from "../../utils/pricing";
import { lineProblem } from "../../utils/cart";

export default function CartItem(prop) {
  const { cartItem, cart, setCart, setSnackBarMessage, setOpenErrorSnackBar } = prop;
  const { t, num, locale } = useStoreSettings();

  function writeCart(updatedCart) {
    localStorage.setItem("cart", JSON.stringify(updatedCart));
    setCart(updatedCart);
  }

  function setQuantity(next) {
    writeCart(
      cart.map((item) =>
        item.product.productId === cartItem.product.productId
          ? { ...item, quantity: next }
          : item
      )
    );
  }

  function handleIncrement() {
    if (cartItem.quantity >= cartItem.product.sku) {
      setSnackBarMessage(t("cart.stockLimit"));
      setOpenErrorSnackBar(true);
      return;
    }
    setQuantity(cartItem.quantity + 1);
  }

  function handleDecrement() {
    if (cartItem.quantity > 1) {
      setQuantity(cartItem.quantity - 1);
      return;
    }
    handleRemove();
  }

  function handleRemove() {
    writeCart(
      cart.filter((item) => item.product.productId !== cartItem.product.productId)
    );
  }

  const problem = lineProblem(cartItem);
  const onSale = isOnSale(cartItem.product);

  return (
    <div className="flex min-w-0 flex-col gap-5 border-b border-line px-6 py-6 sm:flex-row sm:flex-wrap sm:px-7">
      <ImageWell
        src={cartItem.product.productImage}
        alt={productName(cartItem.product, locale)}
        className="h-[110px] w-[110px] flex-none"
      />

      <div className="flex min-w-0 flex-col gap-2 sm:min-w-[200px] sm:flex-1">
        {cartItem.product.productColor ? (
          <div className="telemetry text-xs text-muted">
            {cartItem.product.productColor}
          </div>
        ) : null}

        <Link
          to={`/products/${cartItem.productId}`}
          className="text-lg font-medium leading-snug text-ink hover:text-acid"
        >
          {productName(cartItem.product, locale)}
        </Link>

        <div className={`font-mono text-xs ${problem ? "text-magenta" : "text-dim"}`}>
          {problem === "out"
            ? t("detail.outOfStock")
            : problem === "short"
              ? t("cart.onlyLeft", { count: cartItem.product.sku })
              : t("cart.shipsToday")}
        </div>

        <div className="mt-2 flex gap-4">
          <button
            type="button"
            onClick={handleRemove}
            className="telemetry text-xs text-dim hover:text-magenta"
          >
            {t("cart.remove")}
          </button>
        </div>
      </div>

      <div className="flex items-center justify-between gap-3 sm:flex-col sm:items-end">
        <div className="flex flex-wrap items-baseline gap-x-2 font-display text-xl font-semibold text-ink sm:justify-end">
          {/* the line total has to use the price the server will charge, or the
              cart's own arithmetic disagrees with the total that comes back */}
          <Money amount={effectivePrice(cartItem.product) * cartItem.quantity} />
          {onSale ? (
            <>
              <span className="sr-only">{t("list.was")}</span>
              <s className="font-mono text-[13px] font-medium text-dim">
                <Money amount={cartItem.product.productPrice * cartItem.quantity} />
              </s>
            </>
          ) : null}
        </div>
        <div className="flex h-9 border border-edge">
          <button
            type="button"
            onClick={handleDecrement}
            aria-label={t("cart.decrease")}
            className="flex w-9 items-center justify-center text-dim transition-colors hover:text-acid"
          >
            <Minus />
          </button>
          <span className="flex w-9 items-center justify-center border-x border-edge font-mono text-[13px] font-medium text-ink">
            {num(cartItem.quantity)}
          </span>
          <button
            type="button"
            onClick={handleIncrement}
            aria-label={t("cart.increase")}
            className="flex w-9 items-center justify-center text-dim transition-colors hover:text-acid"
          >
            <Plus />
          </button>
        </div>
      </div>
    </div>
  );
}
