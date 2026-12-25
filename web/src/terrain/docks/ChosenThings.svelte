<script lang="ts">
/** The placed things chosen on the map: which, and what is done with all of them at once. */
import ClipboardPaste from "@lucide/svelte/icons/clipboard-paste";
import Copy from "@lucide/svelte/icons/copy";
import Locate from "@lucide/svelte/icons/locate";
import Scissors from "@lucide/svelte/icons/scissors";
import Trash from "@lucide/svelte/icons/trash";
import { thingRules } from "../../bridge/index.ts";
import { type Tool, Toolbar, t } from "../../controls/index.ts";
import { common } from "../choosing.ts";
import { arrangementLooks, choicesOf } from "../looks.ts";
import NumberRow from "../parts/NumberRow.svelte";
import PlayerRow from "../parts/PlayerRow.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import TextButton from "../parts/TextButton.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { chosen, things: actions, offers } = $derived(editor);
const { things } = $derived(chosen);
const [first] = $derived(things);
const units = $derived(things.filter(({ kind }) => kind === "unit"));
const doodads = $derived(things.filter(({ number }) => chosen.doodads.includes(number)));

const facing = $derived(
  common(things, ({ facing, fileFacing }) => {
    // The one that is set here, whichever way the game has the thing face.
    const degrees = Math.round(((fileFacing ?? facing) * 180_000) / Math.PI) / 1000;
    return ((degrees % 360) + 360) % 360;
  }),
);

const tools = $derived<Tool[]>([
  ...choicesOf(arrangementLooks).map(({ of, name, icon }) => ({
    name,
    icon,
    run: () => actions.arrange(of),
  })),
  "line",
  { name: t("menu.cut"), icon: Scissors, run: actions.cut },
  { name: t("menu.copy"), icon: Copy, run: actions.copy },
  { name: t("menu.paste"), icon: ClipboardPaste, run: actions.paste },
  "line",
  { name: t("terrain.lookAt"), icon: Locate, run: editor.look },
  { name: t("terrain.remove"), icon: Trash, run: actions.remove },
]);
</script>

{#if first}
  <Section title={t("terrain.chosen")} heading={false} framed>
    <h2 class="m-0 mb-1 flex gap-2 text-[length:inherit] font-normal text-normal">
      {#if things.length === 1}
        <span class="min-w-0 flex-1 truncate" title={first.name}>{first.name}</span>
        <span class="font-mono text-mono text-faint">{first.typeId}</span>
      {:else}
        {t("terrain.chosenMany", { count: things.length })}
      {/if}
    </h2>
    <Toolbar label={t("terrain.actions")} {tools} class="mb-1.5 flex-wrap" />
    <Rows>
      {#if units.length > 0}
        <PlayerRow
          players={offers.players}
          value={common(units, ({ owner }) => owner)}
          onpick={(owner) => void actions.own(owner)}
        />
      {/if}
      <NumberRow
        label={t("terrain.facing")}
        value={facing}
        step={15}
        onset={(facing) => actions.set(chosen.numbers, { facing })}
      />
      {#if doodads.length > 0}
        <NumberRow
          label={t("terrain.scale")}
          value={common(doodads, ({ scale }) => scale)}
          least={thingRules.leastScale}
          most={thingRules.mostScale}
          step={0.05}
          onset={(scale) => actions.scale(scale)}
        />
      {/if}
    </Rows>
    <div class="mt-1.5 flex flex-wrap gap-1">
      <TextButton onclick={() => (editor.dialog = "properties")}>{t("terrain.properties")}</TextButton>
      {#if doodads.length > 0}
        <TextButton onclick={actions.settle}>{t("terrain.settle")}</TextButton>
      {/if}
    </div>
  </Section>
{/if}
