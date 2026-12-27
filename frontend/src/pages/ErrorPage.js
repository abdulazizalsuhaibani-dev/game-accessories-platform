import React from "react";
import Error from "../components/error/Error";
import { useStoreSettings } from "../context/StoreSettings";

export default function ErrorPage() {
  const { t } = useStoreSettings();

  return (
    <div>
      <Error errorMessage={t("error.notFound")} errorCode={404} />
    </div>
  );
}
