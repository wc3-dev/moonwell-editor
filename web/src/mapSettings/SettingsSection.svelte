<script lang="ts">
/** One section of the map's settings, under its name and what narrows it. */
import { icons, type Shell, TextButton, t, tCount } from "../controls/index.ts";
import { Fields } from "../fields/index.ts";
import { Folding } from "../values/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";
import Forces from "./Forces.svelte";
import type { GroundSettings } from "./index.ts";
import Players from "./Players.svelte";
import Priorities from "./Priorities.svelte";
import SettingsToolbar from "./SettingsToolbar.svelte";
import { groundOf, sectionLooks } from "./sections.ts";
import Technology from "./Technology.svelte";

type Props = {
  editor: MapSettingsEditor;
  folding: Folding;
  ground: GroundSettings;
  shell: Pick<Shell, "keyOf">;
};

let { editor, folding, ground, shell }: Props = $props();

const { players, section, sheet, technology, view } = $derived(editor);
/** What of the ground it is, which the terrain page shows. */
const ofGround = $derived(groundOf(section));
/** What the core says of any other; null until that is there. */
const answer = $derived(sheet ? view : technology.kind ? technology.view : players.view);
const readOnly = $derived(ofGround ? null : (answer?.readOnly ?? null));

/** What there is to say of the section, under its name. */
const about = $derived.by((): string[] => {
  if (sheet && view) {
    const changed = view.fields.filter((field) => field.changed).length;
    return [
      ...view.facts.map(({ label, value }) => `${label}: ${value}`),
      changed === 0 ? t("details.unchanged") : tCount("details.changed", changed),
    ];
  }
  if (section === "players") return [tCount("mapSettings.playerCount", players.there.length)];
  if (section === "forces" && players.view?.customForces) {
    return [tCount("mapSettings.forceCount", players.view.forces.length)];
  }
  if (technology.kind && technology.tally) {
    const { size } = technology.tally.changed;
    return [size === 0 ? t("mapSettings.noneChanged") : tCount("mapSettings.techChanged", size)];
  }
  return [];
});
</script>

<section class="flex min-h-0 min-w-0 flex-col overflow-hidden" aria-label={sectionLooks[section].name}>
  <div class="shrink-0 px-2 py-[5px]">
    <div class="flex min-h-[22px] items-center gap-2">
      <h3 class="m-0 shrink-0 grow text-title font-semibold text-normal">{sectionLooks[section].name}</h3>
      <SettingsToolbar {editor} {shell} />
      {#if sheet || technology.kind}
        <TextButton disabled={!editor.canReset} onclick={() => void editor.reset()}>
          {t("mapSettings.resetAll")}
        </TextButton>
      {/if}
    </div>
    {#if !ofGround}
      <!-- It has its room before there is something to say. -->
      <div class="min-h-[1lh] text-muted">{about.join(" · ")}</div>
    {/if}
    {#if readOnly !== null}
      <p class="mt-2 mb-0 flex items-center gap-1.5 text-warning">
        <icons.lock size={14} class="shrink-0" />
        {t("details.readOnly", { reason: readOnly })}
      </p>
    {/if}
  </div>
  {#if editor.problem && readOnly === null}
    <p class="mx-2 mt-1.5 text-warning" role="alert">{editor.problem}</p>
  {:else if ofGround}
    {@const { component: Shown, props } = ground[ofGround]}
    <Shown {...props} />
  {:else if answer === null}
    <p class="mx-2 mt-1.5 text-muted">{t("mapSettings.loading")}</p>
  {:else if sheet}
    <!-- Another one starts at its top. -->
    {#key sheet}<Fields panel={editor.panel} />{/key}
  {:else if section === "players"}
    <Players {players} />
  {:else if section === "forces"}
    <Forces {players} {folding} />
  {:else if section === "priorities"}
    <Priorities {players} {folding} />
  {:else}
    <Technology {technology} />
  {/if}
</section>
