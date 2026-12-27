import React, { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import axios from "axios";
import ImageWell from "../shared/ImageWell";
import { ReactComponent as MouseSketch } from "../images/sketches/mouse.svg";
import { ReactComponent as HeadsetSketch } from "../images/sketches/headset.svg";
import { ReactComponent as ControllerSketch } from "../images/sketches/controller.svg";
import { ReactComponent as KeyboardSketch } from "../images/sketches/keyboard.svg";
import { ReactComponent as MonitorSketch } from "../images/sketches/monitor.svg";
import { ReactComponent as ChairSketch } from "../images/sketches/chair.svg";
import { ReactComponent as CrateSketch } from "../images/sketches/crate.svg";
import { API_BASE } from "../../api";
import { useStoreSettings } from "../../context/StoreSettings";
import { categoryKey, categoryLabel } from "../../utils/categoryLabel";
import { ArrowNext } from "../shared/icons";

// The tiles used to be four hardcoded entries carrying invented SKU counts, which
// left the two categories the store actually stocks beyond them — monitors and
// chairs — with no way in at all. /Categories/summary answers with one row per
// category, so the names, the counts and the artwork are all real. The line art
// below is only a fallback for a category whose products carry no image.
const SKETCHES = {
  mice: MouseSketch,
  mouses: MouseSketch,
  headsets: HeadsetSketch,
  controllers: ControllerSketch,
  keyboards: KeyboardSketch,
  monitors: MonitorSketch,
  chairs: ChairSketch,
};

export default function CategoryGrid() {
  const { t, locale } = useStoreSettings();
  const plural = new Intl.PluralRules(locale);
  const [categories, setCategories] = useState([]);

  useEffect(() => {
    let cancelled = false;

    axios
      .get(`${API_BASE}/Categories/summary`)
      .then((response) => {
        if (cancelled) return;
        setCategories(Array.isArray(response.data) ? response.data : []);
      })
      // The rest of the home page is still worth showing. The section renders
      // nothing rather than falling back to a list of categories that may no
      // longer match the catalogue.
      .catch(() => {
        if (!cancelled) setCategories([]);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  if (categories.length === 0) return null;

  return (
    <section className="border-b border-line px-6 py-10 sm:px-11">
      <div className="mb-6 flex items-baseline justify-between gap-4">
        <h2 className="m-0 font-display text-2xl font-semibold text-ink">{t("cat.title")}</h2>
        <Link to="/products" className="link-more">
          {t("cat.all")} <ArrowNext />
        </Link>
      </div>

      <div className="grid gap-4 grid-cols-2 lg:grid-cols-3">
        {categories.map((category) => (
          <Link
            key={category.id}
            // A category id rather than a search term: searching for "mouse" also
            // matched the word in other products' descriptions, so a tile reading
            // five landed on a page of six.
            to={`/products?category=${category.id}`}
            className="panel group transition-colors hover:border-acid"
          >
            <ImageWell
              src={category.topProductImage}
              fallback={SKETCHES[categoryKey(category.categoryName)] ?? CrateSketch}
              alt=""
              className="h-[132px]"
            />
            <div className="border-t border-line p-4 pb-4">
              <div className="font-display text-base font-semibold text-ink">
                {categoryLabel(t, category.categoryName)}
              </div>
              <div className="mt-1 font-mono text-xs text-muted">
                {t(`cat.count.${plural.select(category.productCount)}`, {
                  count: category.productCount,
                })}
              </div>
            </div>
          </Link>
        ))}
      </div>
    </section>
  );
}
