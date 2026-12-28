<script lang="ts">
/** The values of the map's sounds that are chosen: of one all of them, of several what they can share. */
import { type SoundView, soundRules } from "../bridge/index.ts";
import { TextButton, t, UsedByTriggers } from "../controls/index.ts";
import {
  NumberValue,
  SelectValue,
  ShownValue,
  SwitchValue,
  TextValue,
  ValueSection,
} from "../values/index.ts";
import { channels } from "./channels.ts";
import type { NewValues, SoundEditor } from "./editor.svelte.ts";
import FileValues from "./FileValues.svelte";

let { editor, sounds }: { editor: SoundEditor; sounds: SoundView[] } = $props();

const sound = $derived(sounds.length === 1 ? (sounds[0] ?? null) : null);
/** Of music only the file and the name count. */
const music = $derived(sounds.some((each) => each.music));
const placed = $derived(sounds.every(({ is3D }) => is3D));
const uses = $derived(editor.usesOf(sounds));
const { folding } = $derived(editor);

/** What all of them have; null when they differ. */
function shared<Name extends keyof SoundView>(name: Name): SoundView[Name] | null {
  const [first, ...rest] = new Set(sounds.map((each) => each[name]));
  return first === undefined || rest.length > 0 ? null : first;
}
/** The props of a number's row. */
const number = (name: keyof NewValues & keyof SoundView, most: number) => ({
  value: shared(name) as number | null,
  least: 0,
  most,
  placeholder: shared(name) === null ? t("sounds.differ") : "",
  onset: (value: number) => editor.set({ [name]: value }),
});

const { mostVolume, mostFade, leastPitch, mostPitch, mostDistance } = soundRules;
const effects = soundRules.effects.map((of) => ({ of, name: of }));
const missing = (name: "effect" | "channel") => `${shared(name) ?? t("sounds.differ")}`;
/** The props of the row of one that is true or false. */
const toggle = (name: "looping" | "is3D" | "stopOutOfRange") => ({
  on: shared(name),
  mixed: t("sounds.differ"),
  onset: (on: boolean) => editor.set({ [name]: on }),
});
</script>

{#key sounds.map((each) => each.number).join()}
  {#if sound}
    <div class="border-t border-line-faint">
      <TextValue
        label={t("sounds.name")}
        value={sound.name}
        onset={(name) => editor.rename(sound.number, name)}
      />
      <ShownValue label={t("sounds.inScript")} value={sound.scriptName} />
    </div>
    <FileValues {editor} path={sound.path} />
  {/if}

  {#if !music}
    <ValueSection title={t("sounds.values")} {folding}>
      <fieldset class="contents" disabled={!editor.editable}>
        <NumberValue label={t("sounds.volume")} whole step={5} {...number("volume", mostVolume)} />
        <NumberValue
          label={t("sounds.pitch")}
          step={0.05}
          {...number("pitch", mostPitch)}
          least={leastPitch}
        />
        <NumberValue label={t("sounds.fadeIn")} whole {...number("fadeIn", mostFade)} />
        <NumberValue label={t("sounds.fadeOut")} whole {...number("fadeOut", mostFade)} />
        <SelectValue
          label={t("sounds.channel")}
          options={channels}
          value={shared("channel")}
          missing={missing("channel")}
          onpick={(channel) => void editor.set({ channel })}
        />
        <SelectValue
          label={t("sounds.effect")}
          options={effects}
          value={shared("effect")}
          missing={missing("effect")}
          onpick={(effect) => void editor.set({ effect })}
        />
        <SwitchValue label={t("sounds.looping")} {...toggle("looping")} />
        <SwitchValue label={t("sounds.placed")} {...toggle("is3D")} />
        {#if placed}
          <NumberValue
            label={t("sounds.minDistance")}
            inset
            step={100}
            {...number("minDistance", mostDistance)}
          />
          <NumberValue
            label={t("sounds.maxDistance")}
            inset
            step={100}
            {...number("maxDistance", mostDistance)}
          />
          <NumberValue
            label={t("sounds.cutoff")}
            inset
            step={100}
            {...number("distanceCutoff", mostDistance)}
          />
          <SwitchValue label={t("sounds.stopOutOfRange")} inset {...toggle("stopOutOfRange")} />
        {/if}
        {#if sounds.some(({ fromGame }) => fromGame)}
          <div class="px-2 py-1.5">
            <TextButton
              title={t("sounds.resetHint")}
              disabled={!sounds.some(({ changed }) => changed)}
              onclick={() => void editor.reset()}>{t("sounds.reset")}</TextButton
            >
          </div>
        {/if}
      </fieldset>
    </ValueSection>
  {/if}

  <ValueSection title={t("usedBy.title")} {folding} padded>
    <UsedByTriggers uses={uses.found} problem={uses.problem} onopen={editor.showTrigger} />
  </ValueSection>
{/key}
