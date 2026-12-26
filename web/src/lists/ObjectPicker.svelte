<script lang="ts">
/**
 * A search of the objects of some kinds, under the button that opened it (mdlsvensson, 2026-10-27). The arrows move through
 * what it finds, and Enter or a click picks.
 */
import { Command } from "bits-ui";
import type { Kind } from "../bridge/index.ts";
import { Popover, t } from "../controls/index.ts";
import { kindLooks } from "./kinds.ts";
import { iconPath, type ObjectLists } from "./lists.svelte.ts";
import Picture from "./Picture.svelte";
import { fullName, type Listed } from "./search.ts";

type Props = {
  lists: ObjectLists;
  kinds: readonly Kind[];
  /** What else there is to pick, which is listed before something is typed: ids that stand for one picked by chance. */
  others?: readonly Listed[] | undefined;
  /** Objects that are listed too before something is typed, such as those most often picked. */
  first?: readonly Listed[];
  anchor: HTMLElement;
  onpick: (picked: Listed) => void;
  onclose: () => void;
};

let { lists, kinds, others = [], first = [], anchor, onpick, onclose }: Props = $props();

const most = 12;

let box = $state<HTMLElement | null>(null);
let text = $state("");
const found = $derived(
  text.trim() === "" ? [...others, ...first] : lists.search(kinds, text, most, others),
);
const problem = $derived(kinds.map((kind) => lists.problem(kind)).find(Boolean));
const prompt = $derived(
  t("picker.prompt", { what: kinds.map((kind) => kindLooks[kind].many).join(t("picker.and")) }),
);

/** Where the game's object is in its tree, or that it is the map's own. */
const place = ({ entry }: Listed) =>
  (entry.baseId === null ? entry.path : entry.path.slice(0, 1)).join(" · ");

function pick(picked: Listed): void {
  onclose();
  anchor.focus();
  onpick(picked);
}
</script>

<Popover label={prompt} {anchor} {onclose} first={() => box}>
  <Command.Root label={prompt} shouldFilter={false} loop vimBindings={false}>
    <Command.Input
      class="w-[300px] rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
      placeholder={prompt}
      bind:value={text}
      bind:ref={box}
    />
    <Command.List>
      <Command.Viewport>
        {#if problem}
          <p class="m-0 px-2 py-1 text-warning">{problem}</p>
        {:else if text.trim() !== "" && found.length === 0}
          <p class="m-0 px-2 py-1 text-muted">{t("picker.none")}</p>
        {/if}
        {#each found as listed (`${listed.kind}:${listed.entry.id}`)}
          {@const { entry, kind } = listed}
          <Command.Item
            value="{kind}:{entry.id}"
            onSelect={() => pick(listed)}
            class="flex cursor-pointer items-center gap-2 rounded-ui px-2 py-1 outline-none data-selected:bg-hover data-selected:text-normal"
          >
            <Picture path={iconPath(entry)} class="size-4" />
            <span class="max-w-3/4 shrink-0 truncate">{fullName(entry)}</span>
            <span class="truncate text-faint">{place(listed)}</span>
            <span class="ml-auto pl-2 font-mono text-mono text-faint">{entry.id}</span>
          </Command.Item>
        {/each}
      </Command.Viewport>
    </Command.List>
  </Command.Root>
</Popover>
