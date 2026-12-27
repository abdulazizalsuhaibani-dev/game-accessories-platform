import React from "react";
import { Link } from "react-router-dom";
import ImageWell from "../shared/ImageWell";
import HeroImage from "../images/hero.jpg";
import { useStoreSettings } from "../../context/StoreSettings";

export default function Hero() {
  const { t } = useStoreSettings();

  return (
    <section className="grid border-b border-line lg:grid-cols-[1.05fr_.95fr]">
      <div className="flex flex-col justify-center gap-6 border-line bg-chassis px-6 py-12 sm:px-11 sm:py-16 lg:border-e">
        <h1 className="m-0 font-display text-[40px] font-semibold leading-[1.05] tracking-[-.02em] text-ink sm:text-[56px] xl:text-[64px]">
          {t("hero.titleA")}
          <br />
          {t("hero.titleB")}
        </h1>

        <p className="m-0 max-w-[44ch] text-lg leading-relaxed text-dim">{t("hero.lede")}</p>

        <div className="mt-1 flex flex-wrap gap-3">
          <Link to="/products" className="h-12 btn-acid">
            {t("hero.ctaPrimary")}
          </Link>
        </div>
      </div>

      <ImageWell
        src={HeroImage}
        alt=""
        scanlines
        eager
        surface="bg-void"
        className="min-h-[280px] lg:min-h-[440px]"
        imageClassName="object-cover !p-0"
      />
    </section>
  );
}
