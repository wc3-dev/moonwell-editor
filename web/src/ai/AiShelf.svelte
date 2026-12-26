<script lang="ts">
/**
 * The shelf of the AI editor: what can be added to the list on the stage. A click adds a line after the one selected, or at
 * the end.
 */
import FlagTriangleRight from "@lucide/svelte/icons/flag-triangle-right";
import Users from "@lucide/svelte/icons/users";
import { type AiResource, aiRules, part } from "../bridge/index.ts";
import { boxLook, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import LookIcon from "./LookIcon.svelte";
import { newTarget, type OfferGroup, type TypeOf, typesFor } from "./offers.ts";
import { conditionSign, type Look, resourceIcons, resourceNames } from "./rows.ts";
import { targets } from "./texts.ts";

let { editor }: { editor: AiEditor } = $props();

const messages = part("ai");
const { ai, names, here, list, place, types } = $derived(editor);

type Add = (id: string, index: number) => Promise<unknown>;
type Button = { key: string; look: Look; note?: string | undefined; add: Add };
type Buttons = { name: string; buttons: Button[] };

const resources: AiResource[] = ["gold", "lumber"];
const newWorkers = 5;
const newDelay = 60;

const finds = $derived(list === "builds" || list === "units");

const shown = $derived.by((): Buttons[] => {
  if (!ai || !names || !place) return [];
  const one = (buttons: Button[]) => [{ name: t("ai.offer.line"), buttons }];
  switch (list) {
    case "builds":
      return ofTypes(
        typesFor(editor.lists, names, types, here.finds, false),
        ({ kind, code }) =>
          (id, index) =>
            messages.addBuild({ id, index, line: { kind, code, town: aiRules.anyTown } }),
      );
    case "units": {
      const group = editor.groupIndex;
      return ofTypes(
        typesFor(editor.lists, names, types, here.finds, true),
        ({ code }) =>
          (id, index) =>
            messages.addUnit({ id, group, index, line: { code, min: 1, max: 1 } }),
      );
    }
    case "harvests":
      return one(
        resources.map((resource) => ({
          key: resource,
          look: { name: resourceNames[resource], icon: resourceIcons[resource] },
          add: (id, index) =>
            messages.addHarvest({
              id,
              index,
              line: { resource, town: aiRules.mainTown, workers: newWorkers },
            }),
        })),
      );
    case "targets":
      return one(
        targets.map((kind) => ({
          key: kind,
          look: names.target(newTarget(kind)),
          add: (id, index) => messages.addTarget({ id, index, line: newTarget(kind) }),
        })),
      );
    case "groups":
      return one([
        {
          key: "new",
          look: { name: t("ai.offer.newGroup"), icon: "", sign: Users },
          add: (id, index) => messages.addGroup({ id, index }),
        },
      ]);
    case "waves":
      return one(
        ai.groups.map(({ id: group, name }) => ({
          key: `${group}`,
          look: { name, icon: "", sign: FlagTriangleRight },
          add: (id, index) => messages.addWave({ id, index, line: { group, delay: newDelay } }),
        })),
      );
    case "conditions":
      return [
        {
          name: t("ai.offer.condition"),
          buttons: editor.functions.map(({ name, title }) => ({
            key: name,
            look: { name: title, icon: "", sign: conditionSign },
            add: (id, index) => messages.addCondition({ id, index, name }),
          })),
        },
      ];
    default:
      return [];
  }
});

function ofTypes(groups: OfferGroup<TypeOf>[], add: (of: TypeOf) => Add): Buttons[] {
  return groups.map(({ name, offers }) => ({
    name,
    buttons: offers.map(({ key, of, look, note }) => ({ key, look, note, add: add(of) })),
  }));
}
</script>

<section
  class="flex min-h-0 min-w-0 flex-col gap-1.5 overflow-hidden rounded-ui bg-panel px-2 py-2"
  aria-label={t("ai.shelf")}
>
  {#if finds && place}
    {@const label = t(list === "builds" ? "ai.find" : "ai.findUnit")}
    <input
      class="w-full max-w-[320px] shrink-0 px-1.5 {boxLook()}"
      placeholder={label}
      aria-label={label}
      spellcheck="false"
      autocomplete="off"
      bind:value={here.finds}
      onkeydown={(event) => {
        if (event.key !== "Escape" || !here.finds) return;
        event.stopPropagation();
        here.finds = "";
      }}
    />
  {/if}
  <div class="flex min-h-0 flex-1 flex-col gap-2 overflow-auto">
    {#each shown as { name, buttons } (name)}
      <div class="flex flex-col gap-1">
        {#if name}<span class="text-small text-muted">{name}</span>{/if}
        <div class="flex flex-wrap gap-1">
          {#each buttons as { key, look, note, add } (key)}
            <button
              type="button"
              class="flex h-[24px] max-w-[260px] items-center gap-1.5 rounded-ui bg-field px-1.5 text-soft hover:bg-hover hover:text-normal"
              aria-label={t("ai.add", { name: look.name })}
              title={note ? `${look.name} (${note})` : look.name}
              onclick={() => editor.add(add)}
            >
              <LookIcon {look} />
              <span class="truncate">{look.name}</span>
            </button>
          {/each}
        </div>
      </div>
    {:else}
      {#if finds && here.finds}<p class="m-0 text-muted">{t("ai.nothingFound")}</p>{/if}
    {/each}
  </div>
</section>
