<script lang="ts">
/** How the attacks go as a whole: when the first comes, which come again, and what has to be there before. */
import { type AiView, aiRules, part } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { NumberValue, SelectValue, ValueSection } from "../values/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

let { editor, ai }: { editor: AiEditor; ai: AiView } = $props();

const { setAttack } = part("ai");
const forces = $derived([
  { of: aiRules.firstHeroOnly, name: t("ai.firstHeroOnly") },
  ...ai.groups.map(({ id, name }) => ({ of: id, name })),
]);
</script>

<ValueSection title={t("ai.attack")} folding={editor.folding}>
  <fieldset class="contents" disabled={editor.readOnly}>
    <NumberValue
      label={t("ai.initialDelay")}
      value={ai.initialDelay}
      least={0}
      most={aiRules.mostSeconds}
      whole
      onset={(initialDelay) => editor.change((id) => setAttack({ id, initialDelay }))}
    />
    <NumberValue
      label={t("ai.repeatedWaves")}
      value={ai.repeatedWaves}
      least={0}
      most={ai.waves.length}
      whole
      onset={(repeatedWaves) => editor.change((id) => setAttack({ id, repeatedWaves }))}
    />
    <SelectValue
      label={t("ai.minimumForces")}
      options={forces}
      value={ai.minimumForces}
      missing={t("ai.firstHeroOnly")}
      onpick={(minimumForces) => editor.change((id) => setAttack({ id, minimumForces }))}
    />
  </fieldset>
</ValueSection>
