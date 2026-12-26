<script lang="ts">
/** Asks for the path of a light's file, where the core has no window to ask in. */
import { Dialog, DialogButton, t } from "../../controls/index.ts";
import type { LightTool } from "../light/light.svelte.ts";

let { light, asks }: { light: LightTool; asks: "import" | "export" } = $props();

let path = $state("");
const texts = $derived(
  asks === "import"
    ? { title: t("terrain.light.import.title"), action: t("terrain.light.import.do") }
    : { title: t("terrain.light.export.title"), action: t("terrain.light.export.do") },
);
const close = () => {
  light.asks = null;
};

function go(event?: SubmitEvent): void {
  event?.preventDefault();
  const typed = path.trim();
  if (typed) void light[asks](typed);
}
</script>

<Dialog title={texts.title} oncancel={close}>
  <form onsubmit={go}>
    <label>
      {t("terrain.light.path")}
      <input
        class="mt-1 w-full rounded-ui border border-transparent bg-field px-2 py-1 font-mono text-mono text-normal outline-none focus:border-accent"
        spellcheck="false"
        bind:value={path}
      />
    </label>
  </form>
  {#snippet actions()}
    <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" onclick={go}>{texts.action}</DialogButton>
  {/snippet}
</Dialog>
