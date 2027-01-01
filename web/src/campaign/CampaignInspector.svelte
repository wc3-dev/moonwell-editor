<script lang="ts">
/** The inspector of the Campaign Editor: the values of the button or the map chosen, and what is done with it. */
import {
  type Icon,
  IconButton,
  icons,
  nameWithKey,
  sizeText,
  TextButton,
  t,
  withoutColors,
} from "../controls/index.ts";
import {
  Inspector,
  InspectorHead,
  SelectValue,
  ShownValue,
  SwitchValue,
  TextValue,
  ValueRow,
} from "../values/index.ts";
import type { CampaignEditor } from "./editor.svelte.ts";

let { editor }: { editor: CampaignEditor } = $props();

const { button, buttonAt, editable, map, maps } = $derived(editor);

type Action = { id: string; name: string; icon: Icon; off: boolean; run: () => unknown };

const actions = $derived<Action[]>([
  {
    id: "openCampaignMap",
    name: t("command.openCampaignMap"),
    icon: icons.openElsewhere,
    off: editor.opened === null,
    run: editor.openMap,
  },
  ...(map
    ? [
        {
          id: "replaceFile",
          name: t("imports.replace"),
          icon: icons.replace,
          off: !editable,
          run: editor.replaceMap,
        },
        {
          id: "exportFiles",
          name: t("imports.export"),
          icon: icons.fileOutput,
          off: editor.opened === null,
          run: editor.exportMap,
        },
      ]
    : []),
  {
    id: "lineUp",
    name: t("command.lineUp"),
    icon: icons.arrowUp,
    off: !editor.canMove(-1),
    run: () => editor.move(-1),
  },
  {
    id: "lineDown",
    name: t("command.lineDown"),
    icon: icons.arrowDown,
    off: !editor.canMove(1),
    run: () => editor.move(1),
  },
  {
    id: "deleteObject",
    name: t("command.delete"),
    icon: icons.trash,
    off: !editable,
    run: editor.remove,
  },
]);

/** The maps that a button can open, with the one it names that is not there. */
const choices = $derived([
  { of: "", name: t("campaign.opensNone") },
  ...maps.map(({ name }) => ({ of: name, name })),
]);
/** The name of the button's map as the list has it. */
const opens = $derived(
  maps.find(({ name }) => name.toLowerCase() === button?.map.toLowerCase())?.name ?? button?.map,
);
const openedBy = $derived(map ? editor.buttonsOf(map.name) : []);
</script>

<Inspector label={t("campaign.inspector")}>
  {#snippet head()}
    {#if button || map}
      <InspectorHead title={map?.name ?? t("campaign.buttonNumber", { number: buttonAt + 1 })}>
        {#each actions as { id, name, icon, off, run } (id)}
          <IconButton {name} title={nameWithKey(editor, name, id)} {icon} disabled={off} onclick={() => void run()} />
        {/each}
      </InspectorHead>
    {/if}
  {/snippet}
  {#if button}
    <!-- Another one's boxes are made anew, so nothing typed for one shows in the next. -->
    {#key buttonAt}
      <fieldset class="contents" disabled={!editable}>
        <TextValue
          label={t("campaign.chapter")}
          value={button.chapter}
          onset={(chapter) => editor.setButton(buttonAt, { chapter })}
        />
        <TextValue
          label={t("campaign.title")}
          value={button.title}
          onset={(title) => editor.setButton(buttonAt, { title })}
        />
        <SelectValue
          label={t("campaign.map")}
          options={choices}
          value={opens ?? ""}
          onpick={(map) => editor.setButton(buttonAt, { map })}
        />
        <SwitchValue
          label={t("campaign.visible")}
          on={button.visible}
          onset={(visible) => editor.setButton(buttonAt, { visible })}
        />
        <SwitchValue
          label={t("campaign.cinematic")}
          on={button.cinematic}
          onset={(cinematic) => editor.setButton(buttonAt, { cinematic })}
        />
      </fieldset>
    {/key}
  {:else if map}
    {#key map.name}
      <fieldset class="contents" disabled={!editable}>
        <TextValue
          label={t("campaign.mapName")}
          value={map.name}
          onset={(name) => editor.rename(map.name, name)}
        />
      </fieldset>
    {/key}
    <ShownValue label={t("campaign.size")} value={map.size === null ? t("campaign.missing") : sizeText(map.size)} prose />
    <ValueRow label={t("campaign.openedBy")}>
      <span class="flex min-w-0 flex-wrap gap-1 px-1 py-1">
        {#each openedBy as at (at)}
          <TextButton onclick={() => editor.choose({ button: at })}>
            <span class="max-w-[200px] truncate">{withoutColors(editor.buttons[at]?.title ?? "") || at + 1}</span>
          </TextButton>
        {:else}
          <span class="px-0.5 text-muted">{t("campaign.noButton")}</span>
        {/each}
      </span>
    </ValueRow>
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("campaign.pick")}</p>
  {/if}
</Inspector>
