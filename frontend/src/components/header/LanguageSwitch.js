import React from "react";
import { useStoreSettings } from "../../context/StoreSettings";

/** The EN / ع pair — the active half is a step lighter than the header. */
export default function LanguageSwitch() {
  const { locale, setLocale, t } = useStoreSettings();

  const half = (code, label) => {
    const active = locale === code;
    return (
      <button
        key={code}
        type="button"
        onClick={() => setLocale(code)}
        aria-pressed={active}
        className={`flex items-center px-2.5 font-mono text-xs font-medium transition-colors ${
          active ? "bg-line text-ink" : "text-muted hover:text-ink"
        }`}
      >
        {label}
      </button>
    );
  };

  return (
    <div className="flex h-9 flex-none border border-line" role="group" aria-label={t("nav.language")}>
      {half("en", "EN")}
      {half("ar", "ع")}
    </div>
  );
}
