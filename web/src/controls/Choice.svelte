<script lang="ts" generics="Value">
/** A few choices side by side, one of which is in use, on Bits UI's radio group. */
import { RadioGroup } from "bits-ui";
import { passOn } from "./passOn.ts";

type Props = {
  label: string;
  options: { of: Value; name: string; title?: string }[];
  /** The one in use; null for none, so that each can be picked. */
  value: Value | null;
};

let { label, options, value = $bindable() }: Props = $props();
</script>

<RadioGroup.Root
  class="flex flex-wrap gap-1"
  orientation="horizontal"
  aria-label={label}
  value={value === null ? "" : String(value)}
  onkeydowncapture={passOn}
  onValueChange={(picked) => {
    const option = options.find(({ of }) => String(of) === picked);
    if (option) value = option.of;
  }}
>
  {#each options as { of, name, title } (name)}
    <RadioGroup.Item
      value={String(of)}
      {title}
      class="rounded-ui border border-transparent bg-raised px-3 py-0.5 text-soft hover:border-muted data-[state=checked]:bg-selection data-[state=checked]:text-normal"
    >
      {name}
    </RadioGroup.Item>
  {/each}
</RadioGroup.Root>
