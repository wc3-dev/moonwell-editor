<script lang="ts">
/** The values of a camera chosen on the map. */
import type { CameraMark } from "../../bridge/index.ts";
import { NumberRow, Rows, Section, TextButton, TextRow, t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";

let { editor, camera }: { editor: TerrainEditor; camera: CameraMark } = $props();

const { marks } = $derived(editor);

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
</script>

<Section title={t("terrain.cameraChosen")}>
  <div {@attach firstValue(editor)}><Rows>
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
  </Rows></div>
  <div class="mt-1.5 flex flex-wrap gap-1">
    <TextButton onclick={marks.aim}>{t("terrain.cameraAim")}</TextButton>
    <TextButton onclick={editor.lookThrough}>{t("terrain.cameraLook")}</TextButton>
    <TextButton onclick={marks.remove}>{t("terrain.remove")}</TextButton>
  </div>
</Section>
