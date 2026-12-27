import React from "react";
import { Moon, Sun } from "../shared/icons";
import { useStoreSettings } from "../../context/StoreSettings";

/** The dark / light pair — the active half is a step lighter, same pattern as LanguageSwitch. */
export default function ThemeSwitch() {
  const { theme, setTheme, t } = useStoreSettings();

  const half = (mode, label, Icon) => {
    const active = theme === mode;
    return (
      <button
        key={mode}
        type="button"
        onClick={() => setTheme(mode)}
        aria-pressed={active}
        aria-label={label}
        title={label}
        className={`flex items-center px-2.5 font-mono text-xs font-medium transition-colors ${
          active ? "bg-line text-ink" : "text-muted hover:text-ink"
        }`}
      >
        <Icon />
      </button>
    );
  };

  return (
    <div className="flex h-9 flex-none border border-line" role="group" aria-label={t("nav.theme")}>
      {half("dark", t("nav.themeDark"), Moon)}
      {half("light", t("nav.themeLight"), Sun)}
    </div>
  );
}
