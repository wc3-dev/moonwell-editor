<script lang="ts">
/** The placed things chosen on the map: which, what is done with all of them at once, and their values. */
import Boxes from "@lucide/svelte/icons/boxes";
import Copy from "@lucide/svelte/icons/copy";
import Locate from "@lucide/svelte/icons/locate";
import Scissors from "@lucide/svelte/icons/scissors";
import Similar from "@lucide/svelte/icons/square-dashed-mouse-pointer";
import Stamp from "@lucide/svelte/icons/stamp";
import Trash from "@lucide/svelte/icons/trash";
import { IconButton, Section, type Shell, type Tool, Toolbar, t } from "../../controls/index.ts";
import { iconPath, type ObjectLists, Picture } from "../../lists/index.ts";
import { arrangementLooks, choicesOf } from "../looks.ts";
import { objectOf } from "../menu.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import ThingsValues from "./ThingsValues.svelte";

type Props = {
  editor: TerrainEditor;
  lists: ObjectLists;
  shell: Pick<Shell, "showObject">;
};

let { editor, lists, shell }: Props = $props();

const { chosen, things: actions } = $derived(editor);
const { numbers, things } = $derived(chosen);
const [first] = $derived(things);
/** The one type of all of them; undefined when there are more. */
const type = $derived(
  things.every(({ kind, typeId }) => kind === first?.kind && typeId === first.typeId)
    ? first
    : undefined,
);
const kind = $derived(type && objectOf(type, lists));
const entry = $derived(type && kind && lists.find(kind, type.typeId));

const tools = $derived<Tool[]>([
  ...choicesOf(arrangementLooks).map(({ of, name, icon }) => ({
    name,
    icon,
    run: () => actions.arrange(of),
  })),
  "line",
  { name: t("menu.cut"), icon: Scissors, run: actions.cut },
  { name: t("menu.copy"), icon: Copy, run: actions.copy },
  "line",
  { name: t("terrain.lookAt"), icon: Locate, run: editor.look },
  ...(type
    ? [
        { name: t("terrain.chooseLike"), icon: Similar, run: () => actions.chooseLike(type) },
        { name: t("terrain.placeMore"), icon: Stamp, run: () => actions.placeMore(type) },
      ]
    : []),
  { name: t("terrain.remove"), icon: Trash, run: actions.remove },
]);
</script>

{#if first}
  <Section title={t("terrain.chosen")} heading={false}>
    <div class="border-b border-line-faint px-2 py-1.5">
    {#if things.length > 1}
      <h2 class="m-0 mb-1 text-[length:inherit] font-normal text-normal">
        {t("terrain.chosenMany", { count: things.length })}
      </h2>
    {/if}
    {#if type}
      <div class="mb-1 flex items-center gap-2">
        {#if entry}<Picture path={iconPath(entry)} class="size-6" />{/if}
        <span class="min-w-0 flex-1 truncate text-normal" title={type.name}>{type.name}</span>
        <span class="font-mono text-mono text-faint">{type.typeId}</span>
        {#if kind && shell.showObject}
          <IconButton
            name={t("terrain.showObject")}
            icon={Boxes}
            size={14}
            onclick={() => shell.showObject?.(kind, type.typeId)}
          />
        {/if}
      </div>
    {/if}
    <Toolbar label={t("terrain.actions")} {tools} class="flex-wrap" />
    </div>
    <!-- What is typed or half made is of these things, and goes with them. -->
    {#key numbers.join()}<ThingsValues {editor} {lists} onopen={shell.showObject} />{/key}
  </Section>
{/if}
