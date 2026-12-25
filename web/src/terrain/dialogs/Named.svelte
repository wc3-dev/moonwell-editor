<script lang="ts" generics="Item extends { number: number; name: string }">
/** Things with a name each, in a list to add to and take from, and beside it the one picked. */
import Plus from "@lucide/svelte/icons/plus";
import { type Snippet, untrack } from "svelte";
import { t } from "../../controls/index.ts";
import PickList from "../parts/PickList.svelte";
import Rows from "../parts/Rows.svelte";
import TextButton from "../parts/TextButton.svelte";
import TextRow from "../parts/TextRow.svelte";
import { withAt } from "./chances.ts";

type Props = {
  label: string;
  items: Item[];
  /** Another one, which has a number that no other has, nor had when the dialog opened. */
  make: (number: number) => Item;
  onset: (items: Item[]) => void;
  /** What it says while there are none. */
  none: string;
  /** What it shows of the one picked, and how that changes it. */
  children: Snippet<[item: Item, set: (change: Partial<Item>) => void]>;
};

let { label, items, make, onset, none, children }: Props = $props();

let picked = $state(0);
const at = $derived(Math.min(picked, items.length - 1));
const item = $derived(items[at]);

// What drops from one that is removed here has its number until the edit is sent, and would drop from a new one with that.
const before = untrack(() => items);

function add(): void {
  const most = [...before, ...items].reduce((most, { number }) => Math.max(most, number), -1);
  picked = items.length;
  onset([...items, make(most + 1)]);
}

const set = (change: Partial<Item>) => onset(withAt(items, at, change));
</script>

<div class="grid grid-cols-[190px_minmax(0,1fr)] gap-3">
  <div class="flex h-[340px] min-w-0 flex-col gap-1">
    <div class="flex min-h-0 flex-1 flex-col rounded-ui bg-field p-1">
      <PickList
        {label}
        items={items.map(({ name }, at) => ({ key: `${at}`, name: name || `${at + 1}` }))}
        picked={`${at}`}
        onpick={(key) => (picked = Number(key))}
      />
    </div>
    <div class="flex gap-1">
      <TextButton onclick={add}><Plus size={12} />{t("terrain.tables.add")}</TextButton>
      <TextButton disabled={!item} onclick={() => onset(items.toSpliced(at, 1))}>
        {t("terrain.remove")}
      </TextButton>
    </div>
  </div>
  <div class="min-w-0">
    {#if item}
      {#key item.number}
        <div class="mb-2">
          <Rows>
            <TextRow
              label={t("terrain.name")}
              value={item.name}
              onset={async (name) => {
                set({ name } as Partial<Item>);
                return true;
              }}
            />
          </Rows>
        </div>
        {@render children(item, set)}
      {/key}
    {:else}
      <p class="m-0 text-faint">{none}</p>
    {/if}
  </div>
</div>
