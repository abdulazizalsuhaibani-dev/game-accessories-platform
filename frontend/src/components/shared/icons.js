import React from "react";
import AddOutlined from "@mui/icons-material/AddOutlined";
import ArrowBackOutlined from "@mui/icons-material/ArrowBackOutlined";
import ArrowForwardOutlined from "@mui/icons-material/ArrowForwardOutlined";
import CheckOutlined from "@mui/icons-material/CheckOutlined";
import CloseOutlined from "@mui/icons-material/CloseOutlined";
import DarkModeOutlined from "@mui/icons-material/DarkModeOutlined";
import ExpandMoreOutlined from "@mui/icons-material/ExpandMoreOutlined";
import FavoriteBorderOutlined from "@mui/icons-material/FavoriteBorderOutlined";
import FavoriteOutlined from "@mui/icons-material/FavoriteOutlined";
import LightModeOutlined from "@mui/icons-material/LightModeOutlined";
import RemoveOutlined from "@mui/icons-material/RemoveOutlined";
import SearchOutlined from "@mui/icons-material/SearchOutlined";
import StarOutlined from "@mui/icons-material/StarOutlined";
import { useStoreSettings } from "../../context/StoreSettings";

/**
 * The store's one icon set, at one size, in the color of the text around it.
 *
 * Icons that point along the reading direction are mirrored under RTL. The rest
 * (a star, a search glass) are drawings of things and stay as they are.
 */
const icon = (Glyph, { directional = false } = {}) =>
  function Icon({ className = "" }) {
    return (
      <Glyph
        style={{ fontSize: 16 }}
        className={`flex-none ${directional ? "rtl:-scale-x-100" : ""} ${className}`}
      />
    );
  };

export const ArrowNext = icon(ArrowForwardOutlined, { directional: true });
export const ArrowPrev = icon(ArrowBackOutlined, { directional: true });
export const Check = icon(CheckOutlined);
export const Close = icon(CloseOutlined);
export const Chevron = icon(ExpandMoreOutlined);
export const Heart = icon(FavoriteBorderOutlined);
export const HeartFilled = icon(FavoriteOutlined);
export const Minus = icon(RemoveOutlined);
export const Moon = icon(DarkModeOutlined);
export const Plus = icon(AddOutlined);
export const Search = icon(SearchOutlined);
export const Star = icon(StarOutlined);
export const Sun = icon(LightModeOutlined);

/** An average rating: one decimal in the locale's digits, then the star. */
export function Score({ value }) {
  const { num } = useStoreSettings();
  return (
    <span className="inline-flex items-center gap-1 tabular-nums">
      {num(Number(value || 0).toFixed(1))}
      <Star />
    </span>
  );
}
