import React from "react";
import { NavLink } from "react-router-dom";
import Brand from "../shared/Brand";
import { useStoreSettings } from "../../context/StoreSettings";

/**
 * The admin chassis from screens 08-11: a 220px rail with the OPS mark and the
 * Manage nav, and a topbar carrying the section title and its primary action.
 */
export default function AdminLayout({ userData, counts, title, meta, actions, children }) {
  const { t, num } = useStoreSettings();

  const items = [
    { to: "/dashboard", end: true, label: t("admin.overview") },
    { to: "/dashboard/Products", end: false, label: t("admin.products"), count: counts.products },
    {
      to: "/dashboard/Orders",
      end: false,
      label: t("admin.orders"),
      count: counts.unshipped,
      alert: true,
    },
    { to: "/dashboard/Users", end: false, label: t("admin.users"), count: counts.users },
  ];

  const nameParts = [userData?.firstName, userData?.lastName].filter(Boolean);
  const initials = nameParts.map((part) => part[0]).join("").toUpperCase();
  const displayName = nameParts.join(" ");

  return (
    <div className="flex min-h-[calc(100vh-96px)] bg-chassis max-lg:flex-col">
      <div className="flex w-[220px] flex-none flex-col border-line bg-panel max-lg:w-full max-lg:border-b lg:border-e">
        <div className="flex h-16 items-center gap-2 border-b border-line px-5">
          <Brand to="/" size="sm" badge={t("admin.ops")} />
        </div>

        <nav className="flex flex-col gap-1 p-3 pt-4">
          <div className="px-2 pb-2.5 font-mono text-xs font-medium text-muted">
            {t("admin.manage")}
          </div>
          {items.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={({ isActive }) =>
                `flex items-center gap-2 px-2 py-2.5 telemetry text-xs transition-colors ${
                  isActive
                    ? "bg-well text-ink shadow-[inset_2px_0_0_var(--color-acid)] rtl:shadow-[inset_-2px_0_0_var(--color-acid)]"
                    : "text-dim hover:text-ink"
                }`
              }
            >
              {({ isActive }) => (
                <>
                  <span>{item.label}</span>
                  {item.count != null ? (
                    <span
                      className={`ms-auto ${
                        item.alert && item.count > 0 && !isActive
                          ? "bg-magenta-fill px-1.5 py-0.5 text-xs text-white"
                          : "text-muted"
                      }`}
                    >
                      {num(item.count.toLocaleString("en-US"))}
                    </span>
                  ) : null}
                </>
              )}
            </NavLink>
          ))}
        </nav>

        {userData ? (
          <div className="mt-auto flex items-center gap-2 border-t border-line p-4 max-lg:hidden">
            <div className="flex h-8 w-8 flex-none items-center justify-center bg-line font-display text-xs font-semibold text-ink">
              {initials || "AD"}
            </div>
            <div className="min-w-0">
              <div className="truncate text-xs font-medium text-ink">{displayName}</div>
              <div className="mt-1 telemetry text-xs text-muted">
                {t("admin.label")}
              </div>
            </div>
          </div>
        ) : null}
      </div>

      <div className="min-w-0 flex-1">
        <div className="flex h-16 items-center justify-between gap-4 border-b border-line bg-panel px-6">
          <div>
            <div className="telemetry text-xs text-muted">{t("admin.label")}</div>
            <h1 className="m-0 mt-2 font-display text-xl font-semibold text-ink">
              {title}
              {meta ? <span className="ms-2 text-[13px] text-muted">{meta}</span> : null}
            </h1>
          </div>
          <div className="flex items-center gap-2">{actions}</div>
        </div>

        {children}
      </div>
    </div>
  );
}
