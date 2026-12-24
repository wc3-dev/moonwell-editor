<script lang="ts">
/** A button that lists the object's own values, and puts the one clicked into the text at the cursor. */
import Plus from "@lucide/svelte/icons/plus";
import { Choice, Popover, t } from "../controls/index.ts";
import { codeOf, formsFor, type NumberForm, shownAs } from "./placeholders.ts";
import { numberAt, type Source } from "./source.ts";

type Props = {
  source: Source;
  /** The level whose values it puts in. */
  level: number;
  oninsert: (code: string) => void;
};

let { source, level, oninsert }: Props = $props();

let button = $state<HTMLButtonElement>();
let open = $state(false);

// How the values show, once it is put in: as it is, or always in one form.
const forms: { of: NumberForm | "auto"; name: string; title: string }[] = [
  { of: "auto", name: t("insertValue.auto"), title: t("insertValue.autoMore") },
  { of: ".", name: t("insertValue.decimal"), title: t("insertValue.decimalMore") },
  { of: "%", name: t("insertValue.percent"), title: t("insertValue.percentMore") },
];
let form = $state<NumberForm | "auto">("auto");

const [id = ""] = $derived(source.ids);
const leveled = $derived(source.values.some((value) => value.leveled));
const values = $derived(
  source.values.map(({ key, name, leveled }) => {
    const at = leveled ? level : 0;
    const number = numberAt(source, key, at);
    const shownIn = form === "auto" ? (formsFor(number)[0] ?? "") : form;
    return {
      name,
      code: codeOf({ id, key, level: at, form: shownIn }),
      shown: number === undefined ? "" : shownAs(number, shownIn),
    };
  }),
);

/** The text keeps the focus, and with it its cursor. */
const keepFocus = (event: PointerEvent) => event.preventDefault();
</script>

<button
  type="button"
  class="flex items-center gap-1 rounded-ui border border-transparent bg-raised px-2 text-soft hover:border-accent hover:text-normal"
  aria-haspopup="dialog"
  aria-expanded={open}
  bind:this={button}
  onpointerdown={keepFocus}
  onclick={() => (open = !open)}
>
  <Plus size={13} />
  {t("insertValue.title")}
</button>

{#if open && button}
  <Popover label={t("insertValue.title")} anchor={button} onclose={() => (open = false)}>
    <p class="m-0 px-2 py-1 text-faint">
      {leveled ? t("insertValue.noteLevel", { level }) : t("insertValue.note")}
    </p>
    {#each values as { name, code, shown } (code)}
      <button
        type="button"
        class="flex w-full items-center gap-3 rounded-ui px-2 py-0.5 text-left hover:bg-hover hover:text-normal"
        onpointerdown={keepFocus}
        onclick={() => {
          open = false;
          oninsert(code);
        }}
      >
        <span class="flex-1">{name}</span>
        <span class="font-mono text-mono text-faint">{code}</span>
        <span class="font-mono text-mono text-muted">{shown}</span>
      </button>
    {/each}
    <div class="mt-1 flex items-center gap-2 border-t border-line px-2 py-1.5">
      <span class="text-muted">{t("insertValue.form")}</span>
      <Choice label={t("insertValue.form")} options={forms} bind:value={form} />
    </div>
  </Popover>
{/if}
