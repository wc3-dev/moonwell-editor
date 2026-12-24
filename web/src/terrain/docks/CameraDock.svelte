<script lang="ts">
/** The Cameras tools: a new one from the view, the map's cameras by name, and the values of the one chosen. */
import { t } from "../../controls/index.ts";
import NumberRow from "../parts/NumberRow.svelte";
import PickList from "../parts/PickList.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import TextButton from "../parts/TextButton.svelte";
import TextRow from "../parts/TextRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { chosen, drawn, marks } = $derived(editor);
const { camera } = $derived(chosen);
const cameras = $derived(drawn.scene?.cameras ?? []);

const values = [
  { value: "x", name: t("terrain.camera.x"), step: 32 },
  { value: "y", name: t("terrain.camera.y"), step: 32 },
  { value: "z", name: t("terrain.camera.z"), step: 10 },
  { value: "distance", name: t("terrain.camera.distance"), step: 50 },
  { value: "rotation", name: t("terrain.camera.rotation"), step: 1 },
  { value: "angleOfAttack", name: t("terrain.camera.angleOfAttack"), step: 1 },
  { value: "roll", name: t("terrain.camera.roll"), step: 1 },
  { value: "fieldOfView", name: t("terrain.camera.fieldOfView"), step: 1 },
  { value: "nearZ", name: t("terrain.camera.nearZ"), step: 10 },
  { value: "farZ", name: t("terrain.camera.farZ"), step: 100 },
  { value: "localPitch", name: t("terrain.camera.localPitch"), step: 1 },
  { value: "localYaw", name: t("terrain.camera.localYaw"), step: 1 },
  { value: "localRoll", name: t("terrain.camera.localRoll"), step: 1 },
] as const;

const choose = (number: string) => {
  chosen.mark = { kind: "camera", number: Number(number) };
};
</script>

<div>
  <TextButton onclick={marks.newCamera}>{t("terrain.cameraFromView")}</TextButton>
</div>
{#if camera}
  <Section title={t("terrain.chosen")} heading={false} framed>
    <Rows>
      {#key camera.number}
        <TextRow label={t("terrain.name")} value={camera.name} onset={(name) => marks.setCamera({ name })} />
        {#each values as { value, name, step } (value)}
          <NumberRow
            label={name}
            value={camera[value]}
            {step}
            onset={(to) => marks.setCamera({ [value]: to })}
          />
        {/each}
      {/key}
    </Rows>
    <div class="mt-1.5 flex flex-wrap gap-1">
      <TextButton onclick={marks.aim}>{t("terrain.cameraAim")}</TextButton>
      <TextButton onclick={marks.lookThrough}>{t("terrain.cameraLook")}</TextButton>
      <TextButton onclick={marks.remove}>{t("terrain.remove")}</TextButton>
    </div>
  </Section>
{/if}
<Section
  title={t("terrain.group.cameras")}
  note={`${cameras.length}`}
  class="flex min-h-0 flex-1 flex-col"
>
  <PickList
    label={t("terrain.group.cameras")}
    items={cameras.map(({ number, name }) => ({ key: `${number}`, name }))}
    picked={camera ? `${camera.number}` : ""}
    onpick={choose}
    onopen={marks.lookThrough}
  />
</Section>
