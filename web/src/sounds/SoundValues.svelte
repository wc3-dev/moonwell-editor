<script lang="ts">
/** The values of the map's sounds that are chosen: of one all of them, of several what they can share. */
import { type SoundView, soundRules } from "../bridge/index.ts";
import {
  CheckRow,
  NumberRow,
  Row,
  Rows,
  Section,
  SelectRow,
  TextButton,
  TextRow,
  t,
  UsedByTriggers,
} from "../controls/index.ts";
import { channels } from "./channels.ts";
import type { NewValues, SoundEditor } from "./editor.svelte.ts";
import FileValues from "./FileValues.svelte";

let { editor, sounds }: { editor: SoundEditor; sounds: SoundView[] } = $props();

const sound = $derived(sounds.length === 1 ? (sounds[0] ?? null) : null);
/** Of music only the file and the name count. */
const music = $derived(sounds.some((each) => each.music));
const placed = $derived(sounds.every(({ is3D }) => is3D));
const uses = $derived(editor.usesOf(sounds));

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
</script>

{#key sounds.map((each) => each.number).join()}
  {#if sound}
    <Section title={t("sounds.name")} heading={false}>
      <Rows>
        <TextRow
          label={t("sounds.name")}
          value={sound.name}
          onset={(name) => editor.rename(sound.number, name)}
        />
        <Row label={t("sounds.inScript")}>
          <span class="block truncate font-mono text-mono text-muted select-text" title={sound.scriptName}>
            {sound.scriptName}
          </span>
        </Row>
      </Rows>
    </Section>
    <FileValues {editor} path={sound.path} />
  {/if}

  {#if !music}
    <Section title={t("sounds.values")}>
      <fieldset class="contents" disabled={!editor.editable}>
        <Rows>
          <NumberRow label={t("sounds.volume")} whole step={5} {...number("volume", mostVolume)} />
          <NumberRow
            label={t("sounds.pitch")}
            step={0.05}
            {...number("pitch", mostPitch)}
            least={leastPitch}
          />
          <NumberRow label={t("sounds.fadeIn")} whole {...number("fadeIn", mostFade)} />
          <NumberRow label={t("sounds.fadeOut")} whole {...number("fadeOut", mostFade)} />
          <SelectRow
            label={t("sounds.channel")}
            options={channels}
            value={shared("channel")}
            missing={missing("channel")}
            onpick={(channel) => void editor.set({ channel })}
          />
          <SelectRow
            label={t("sounds.effect")}
            options={effects}
            value={shared("effect")}
            missing={missing("effect")}
            onpick={(effect) => void editor.set({ effect })}
          />
        </Rows>
        <div class="mt-1.5 flex flex-col gap-1">
          <CheckRow
            name={t("sounds.looping")}
            on={shared("looping")}
            onchange={(looping) => void editor.set({ looping })}
          />
          <CheckRow name={t("sounds.placed")} on={shared("is3D")} onchange={(is3D) => void editor.set({ is3D })} />
        </div>
        {#if placed}
          <div class="mt-1.5"><Rows>
            <NumberRow label={t("sounds.minDistance")} step={100} {...number("minDistance", mostDistance)} />
            <NumberRow label={t("sounds.maxDistance")} step={100} {...number("maxDistance", mostDistance)} />
            <NumberRow label={t("sounds.cutoff")} step={100} {...number("distanceCutoff", mostDistance)} />
          </Rows></div>
          <div class="mt-1.5">
            <CheckRow
              name={t("sounds.stopOutOfRange")}
              on={shared("stopOutOfRange")}
              onchange={(stopOutOfRange) => void editor.set({ stopOutOfRange })}
            />
          </div>
        {/if}
        {#if sounds.some(({ fromGame }) => fromGame)}
          <div class="mt-1.5">
            <TextButton
              title={t("sounds.resetHint")}
              disabled={!sounds.some(({ changed }) => changed)}
              onclick={() => void editor.reset()}>{t("sounds.reset")}</TextButton
            >
          </div>
        {/if}
      </fieldset>
    </Section>
  {/if}

  <Section title={t("usedBy.title")}>
    <UsedByTriggers uses={uses.found} problem={uses.problem} onopen={editor.showTrigger} />
  </Section>
{/key}
