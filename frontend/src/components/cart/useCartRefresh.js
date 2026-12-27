import { useCallback, useEffect, useRef } from "react";
import axios from "axios";
import { API_BASE } from "../../api";

/**
 * Brings the cart's products up to date with the catalogue.
 *
 * A cart line carries a copy of the product from the moment it was added, and it
 * can sit in localStorage for weeks. Its stock and price are only as good as that
 * day, and since nothing out of stock can be added, a stale copy always says "in
 * stock". The API does check, but on the last call of checkout, after the payment
 * has been recorded.
 *
 * Refreshes once on mount, and returns the same refresh for a check at a moment
 * that matters. It resolves to the up-to-date cart.
 */
export default function useCartRefresh(cart, setCart) {
  const cartRef = useRef(cart);
  cartRef.current = cart;
  const mounted = useRef(false);

  const refresh = useCallback(async () => {
    const latest = new Map();

    await Promise.all(
      cartRef.current.map(async ({ product: { productId } }) => {
        try {
          const response = await axios.get(`${API_BASE}/Products/${productId}`);
          if (response.data?.productId) latest.set(productId, response.data);
        } catch (error) {
          // Gone from the catalogue is the same to a shopper as out of stock.
          // Any other failure says nothing about the product, so the copy stands.
          if (error.response?.status === 404) latest.set(productId, { sku: 0 });
        }
      })
    );

    // Read again after the wait: a quantity may have changed in the meantime.
    const current = cartRef.current;
    const next = current.map((line) => {
      const product = { ...line.product, ...latest.get(line.product.productId) };
      return { ...line, product, sku: product.sku };
    });

    // Once the screen is gone its idea of the cart may be out of date too.
    if (mounted.current && JSON.stringify(next) !== JSON.stringify(current)) {
      localStorage.setItem("cart", JSON.stringify(next));
      setCart(next);
    }
    return next;
  }, [setCart]);

  useEffect(() => {
    mounted.current = true;
    refresh();
    return () => {
      mounted.current = false;
    };
  }, [refresh]);

  return refresh;
}
