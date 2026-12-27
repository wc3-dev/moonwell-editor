<script lang="ts">
/** Asks for the path of a light's file, where the core has no window to ask in. */
import { PathDialog, t } from "../../controls/index.ts";
import type { LightTool } from "../light/light.svelte.ts";

let { light, asks }: { light: LightTool; asks: "import" | "export" } = $props();

const texts = $derived(
  asks === "import"
    ? { title: t("terrain.light.import.title"), action: t("terrain.light.import.do") }
    : { title: t("terrain.light.export.title"), action: t("terrain.light.export.do") },
);
</script>

<PathDialog
  {...texts}
  label={t("terrain.light.path")}
  onpath={(path) => light[asks](path)}
  oncancel={() => {
    light.asks = null;
  }}
/>
