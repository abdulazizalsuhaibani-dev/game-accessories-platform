import React from "react";
import { Minus, Plus } from "../shared/icons";
import { useStoreSettings } from "../../context/StoreSettings";

const ENTRY_COUNT = 7;

export default function Faq() {
  const { t } = useStoreSettings();
  const entries = Array.from({ length: ENTRY_COUNT }, (_, index) => index + 1);

  return (
    <div className="bg-chassis">
      <div className="border-b border-line px-6 py-4 sm:px-7">
        <h1 className="m-0 font-display text-2xl font-semibold text-ink">{t("faq.title")}</h1>
      </div>

      <div className="mx-auto max-w-3xl px-6 py-8 sm:px-7">
        <div className="flex flex-col gap-px border border-line bg-line">
          {entries.map((n) => (
            <details key={n} className="group bg-panel p-4">
              <summary className="cursor-pointer list-none text-[15px] font-medium text-ink [&::-webkit-details-marker]:hidden">
                <span className="flex items-center justify-between gap-4">
                  {t(`faq.q${n}`)}
                  <Plus className="text-dim group-open:hidden" />
                  <Minus className="hidden text-dim group-open:block" />
                </span>
              </summary>
              <p className="m-0 mt-3 text-sm leading-relaxed text-dim">{t(`faq.a${n}`)}</p>
            </details>
          ))}
        </div>
      </div>
    </div>
  );
}
