/** @type {import('tailwindcss').Config} */

// "Arcade" direction — dark chassis, acid accent, mono telemetry labels,
// angular cuts and hard offset shadows. Token names mirror the design doc.
module.exports = {
  content: ["./src/**/*.{js,jsx,ts,tsx}"],
  theme: {
    extend: {
      colors: {
        // Every value below is a CSS custom property (defined in src/index.css,
        // dark on :root, overridden by [data-theme="light"]) — no literal hex
        // lives here, so a theme toggle needs no Tailwind rebuild.
        void: "var(--color-void)", // page ground
        chassis: "var(--color-chassis)", // screen body
        panel: "var(--color-panel)", // raised panel / header bar
        well: "var(--color-well)", // image wells, inset surfaces
        line: "var(--color-line)", // standard hairline
        seam: "var(--color-seam)", // faint hairline between table rows
        edge: "var(--color-edge)", // secondary button and field border
        field: "var(--color-field)", // inside of an editable field
        muted: "var(--color-muted)", // tertiary text
        dim: "var(--color-dim)", // body text
        ink: "var(--color-ink)", // primary text
        acid: {
          DEFAULT: "var(--color-acid)",
          hi: "var(--color-acid-hi)",
        },
        magenta: "var(--color-magenta)", // text, borders and dots
        "magenta-fill": "var(--color-magenta-fill)", // behind white text
        amber: "var(--color-amber)",
        // Fixed neon regardless of theme — reserved for the logo mark
        // (components/shared/Brand.js), a brand-identity element that should
        // stay recognizable rather than adapt like everything else.
        brand: "var(--color-brand)",
        "brand-magenta": "var(--color-brand-magenta)",
        "on-brand": "var(--color-on-brand)",
      },
      fontFamily: {
        display: ["'Chakra Petch'", "Cairo", "sans-serif"],
        sans: ["'Space Grotesk'", "'IBM Plex Sans Arabic'", "system-ui", "sans-serif"],
        mono: ["var(--font-mono)"], // per language, see src/index.css
        // Arabic counterparts — Cairo for display, Plex Sans Arabic for body.
        "display-ar": ["Cairo", "sans-serif"],
        "sans-ar": ["'IBM Plex Sans Arabic'", "sans-serif"],
      },
      letterSpacing: {
        wordmark: "0.06em",
      },
      boxShadow: {
        // The signature hard offset — no blur, magenta behind acid.
        offset: "4px 4px 0 #ff2e6b",
        menu: "4px 4px 0 var(--shadow-hard)",
      },
      backgroundImage: {
        scanlines:
          "repeating-linear-gradient(0deg,var(--scanline-rgba) 0 1px,transparent 1px 4px)",
      },
      transitionTimingFunction: {
        DEFAULT: "cubic-bezier(0.22, 1, 0.36, 1)",
      },
    },
  },
  plugins: [],
};
