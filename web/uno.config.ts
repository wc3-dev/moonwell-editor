import extractorSvelte from "@unocss/extractor-svelte";
import { defineConfig, presetWind4 } from "unocss";

// The theme's colours and fonts as utilities: bg-panel, text-normal, border-line, font-mono and so on. The values are the
// CSS variables the theme puts on the page (settings/themes/page.ts). `line` is border.normal, `deep` is background.base
// (text-base is a font size), and `normal` and `soft` are text colours, so border-normal draws in the text colour.
const colors = {
  deep: "var(--background-base)",
  panel: "var(--background-panel)",
  gutter: "var(--background-gutter)",
  raised: "var(--background-raised)",
  hover: "var(--background-hover)",
  field: "var(--background-field)",
  selection: "var(--background-selection)",
  button: "var(--background-button)",
  line: { DEFAULT: "var(--border-normal)", faint: "var(--border-faint)" },
  normal: "var(--text-normal)",
  soft: "var(--text-soft)",
  muted: "var(--text-muted)",
  faint: "var(--text-faint)",
  accent: {
    DEFAULT: "var(--accent-normal)",
    text: "var(--accent-text)",
    background: "var(--accent-background)",
  },
  changed: "var(--state-changed)",
  warning: { DEFAULT: "var(--state-warning)", background: "var(--state-warning-background)" },
  kind: {
    unit: "var(--kind-unit)",
    item: "var(--kind-item)",
    destructable: "var(--kind-destructable)",
    doodad: "var(--kind-doodad)",
    ability: "var(--kind-ability)",
    buff: "var(--kind-buff)",
    upgrade: "var(--kind-upgrade)",
  },
};

// Wind4 mixes every colour for its opacity, even at full strength, and in development puts a comment after it. Without an
// opacity, the colour itself is enough.
function plainColor(value: string): string {
  return value.replace(
    /^color-mix\(in \w+, (var\(--[\w-]+\)|#\w+) (var\(--un-[\w-]+-opacity\)|\d+%), transparent\)(?: \/\*.*\*\/)?$/,
    (_, color: string, opacity: string) =>
      opacity.endsWith("%") ? `color-mix(in oklab, ${color} ${opacity}, transparent)` : color,
  );
}

const cssLayers: Record<string, string> = { default: "utilities", shortcuts: "components" };

export default defineConfig({
  presets: [presetWind4()],
  postprocess: (util) => {
    for (const entry of util.entries) {
      if (typeof entry[1] === "string") entry[1] = plainColor(entry[1]);
    }
  },
  theme: {
    colors,
    font: {
      sans: "var(--font-ui)",
      mono: "var(--font-mono)",
      tooltip: "var(--font-tooltip)",
      cards: "var(--font-cards)",
    },
    // One size for the interface, the body's; these are the few others.
    text: {
      title: { fontSize: "13px", lineHeight: "18px" },
      small: { fontSize: "11px", lineHeight: "14px" },
      mono: { fontSize: "11.5px" },
    },
    radius: { ui: "var(--radius-ui)" },
    // What Bits UI says of an entry of a list: data-disabled:opacity-40 and so on.
    data: { disabled: "disabled", highlighted: "highlighted", selected: "selected" },
  },
  extractors: [extractorSvelte()],
  content: { pipeline: { include: [/\.(svelte|ts|html)($|\?)/] } },
  // Real cascade layers, in the order base.css sets, so that its rules outside the layers beat every class.
  outputToCssLayers: { cssLayerName: (layer) => cssLayers[layer] ?? layer },
});
