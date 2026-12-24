<script lang="ts">
/** The Select tools: whether they choose things or a piece of the ground, and what is chosen. */
import MousePointer2 from "@lucide/svelte/icons/mouse-pointer-2";
import Scan from "@lucide/svelte/icons/scan";
import { t } from "../../controls/index.ts";
import { choicesOf } from "../looks.ts";
import IconChoice from "../parts/IconChoice.svelte";
import Section from "../parts/Section.svelte";
import TextButton from "../parts/TextButton.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import ChosenThings from "./ChosenThings.svelte";
import PasteOptions from "./PasteOptions.svelte";

let { editor }: { editor: TerrainEditor } = $props();

const { tools, chosen, things } = $derived(editor);
const { area } = $derived(chosen);

const looks = {
  things: { name: t("terrain.selects.things"), icon: MousePointer2 },
  ground: { name: t("terrain.selects.ground"), icon: Scan },
};
</script>

<Section title={t("terrain.tool")} note={looks[tools.selects].name}>
  <IconChoice
    label={t("terrain.tool")}
    options={choicesOf(looks)}
    value={tools.selects}
    onpick={(selects) => editor.choose(selects)}
  />
</Section>
{#if tools.selects === "ground"}
  <Section title={t("terrain.selects.ground")} heading={false} framed>
    <p class="m-0 mb-1.5 {area ? 'text-normal' : 'text-faint'}">
      {area
        ? t("terrain.areaSize", { across: area.right - area.left + 1, up: area.top - area.bottom + 1 })
        : t("terrain.areaNone")}
    </p>
    <div class="flex gap-1">
      <TextButton disabled={!area} onclick={things.copy}>{t("menu.copy")}</TextButton>
      <TextButton onclick={things.paste}>{t("menu.paste")}</TextButton>
    </div>
  </Section>
{/if}
<ChosenThings {editor} />
{#if editor.clip.pasting || tools.selects === "ground"}
  <PasteOptions {editor} />
{/if}
