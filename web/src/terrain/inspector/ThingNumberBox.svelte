<script lang="ts" module>
import type { ThingProperties, ThingValue } from "../../bridge/index.ts";

/** The values that are a number. */
export type NumberName = {
  [Name in ThingValue]: ThingProperties[Name] extends number ? Name : never;
}[ThingValue];
</script>

<script lang="ts">
/** The box of a number that the things chosen have. It is empty when they do not all have the same. */
import type { ComponentProps } from "svelte";
import { t, NumberInput } from "../../controls/index.ts";
import { typeLook } from "../../values/index.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";

type Props = {
  values: ChosenValues;
  of: NumberName;
  /** Whether it is too narrow for a word. */
  narrow?: boolean;
} & Omit<
  ComponentProps<typeof NumberInput>,
  "value" | "onset" | "look" | "snug"
>;

let { values, of, narrow = false, placeholder, ...rest }: Props = $props();
</script>

<NumberInput
  {...rest}
  value={values.one(of)}
  placeholder={values.differs(of) ? (narrow ? "…" : t("terrain.prop.several")) : placeholder}
  look={(wrong) => typeLook({ wrong: wrong || values.refusal(of) !== "" })}
  snug
  onset={(to) => values.set({ [of]: to })}
/>
