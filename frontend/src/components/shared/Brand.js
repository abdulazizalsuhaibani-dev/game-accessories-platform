import React from "react";
import { Link } from "react-router-dom";

/**
 * The acid mark with its corner cut, plus the Game/Acc wordmark. The wordmark
 * stays Latin in both languages — it's the brand, not copy.
 */
export default function Brand({ to = "/", size = "md", badge }) {
  const mark = size === "sm" ? "h-5 w-5" : "h-[22px] w-[22px]";
  const word = size === "sm" ? "text-[15px]" : "text-lg";

  const content = (
    <>
      <span className={`${mark} flex-none bg-brand clip-mark`} aria-hidden="true" />
      <span
        className={`${word} whitespace-nowrap font-display font-semibold uppercase tracking-wordmark text-ink`}
        dir="ltr"
      >
        Game/Acc
      </span>
      {badge ? (
        <span className="bg-brand-magenta px-1.5 py-0.5 font-mono text-xs font-medium text-on-brand">
          {badge}
        </span>
      ) : null}
    </>
  );

  if (!to) {
    return <div className="flex items-center gap-2">{content}</div>;
  }

  return (
    <Link to={to} className="flex items-center gap-2" aria-label="Game/Acc home">
      {content}
    </Link>
  );
}
