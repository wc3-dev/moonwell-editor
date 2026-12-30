<script lang="ts" generics="Value extends string">
/** A few choices side by side as icons, one of which is in use, on Bits UI's radio group. */
import { RadioGroup } from "bits-ui";
import { passOn } from "../../controls/index.ts";
import type { Look } from "../looks.ts";

type Props = {
  label: string;
  options: readonly (Look & { of: Value })[];
  value: Value | null;
  onpick: (value: Value) => void;
  /** Whether it stands in a row. */
  small?: boolean;
  disabled?: boolean;
};

let { label, options, value, onpick, small = false, disabled = false }: Props = $props();
</script>

<RadioGroup.Root
  class="flex flex-wrap gap-0.5"
  orientation="horizontal"
  aria-label={label}
  value={value ?? ""}
  onkeydowncapture={passOn}
  {disabled}
  onValueChange={(picked) => onpick(picked as Value)}
>
  {#each options as { of, name, icon: Icon, color, hint } (of)}
    <RadioGroup.Item
      value={of}
      title={hint ?? name}
      aria-label={name}
      class="grid place-items-center rounded-ui border data-disabled:opacity-45 {small
        ? 'h-5 w-6'
        : 'h-[26px] w-[30px]'} {of === value
        ? `border-accent bg-accent-background ${color ?? 'text-accent-text'}`
        : `border-transparent bg-raised ${color ? `${color} opacity-70 hover:opacity-100` : 'text-muted hover:text-normal'}`}"
    >
      <Icon size={small ? 12 : 16} />
    </RadioGroup.Item>
  {/each}
</RadioGroup.Root>
