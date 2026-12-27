import React from "react";
import { useStoreSettings } from "../../context/StoreSettings";

/**
 * The store's four promises, in one still line above the header. It used to be a
 * marquee, which showed each promise for a moment and competed with everything
 * under it. It sits outside the sticky header, so it scrolls away with the page.
 */
export default function PromiseBar() {
  const { t } = useStoreSettings();
  const promises = [
    t("ticker.returns"),
    t("ticker.ships"),
    t("ticker.warranty"),
    t("ticker.priceMatch"),
  ];

  return (
    <ul className="m-0 grid list-none grid-cols-[auto_auto] justify-between gap-x-4 gap-y-1 border-b border-line bg-void px-4 py-2 telemetry text-xs text-dim sm:flex sm:h-8 sm:items-center sm:justify-between sm:px-7 sm:py-0">
      {promises.map((promise) => (
        <li key={promise}>{promise}</li>
      ))}
    </ul>
  );
}
