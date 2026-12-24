<script lang="ts">
/** The box of a field that holds a number. */
import type { FieldView } from "../bridge/index.ts";
import { NumberBox } from "../controls/index.ts";
import { typeLook } from "./looks.ts";
import { realText } from "./values.ts";

type Props = {
  field: FieldView;
  look: string;
  /** What World Editor shows for a field that holds nothing. */
  empty: string;
  inCell: boolean;
  set: (value: string) => Promise<boolean>;
  dropped: () => void;
  wrong: boolean;
};

let { field, look, empty, inCell, set, dropped, wrong }: Props = $props();
</script>

<NumberBox
  label={field.label}
  shown={field.type === "float" ? realText(field.value) : field.value}
  now={Number(field.value)}
  whole={field.type === "int"}
  wide={inCell}
  class="{look} {typeLook}"
  placeholder={empty}
  data-field="{field.id}:{field.level}"
  {wrong}
  {set}
  {dropped}
/>
