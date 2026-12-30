<script lang="ts">
/** What an AI is called, which race it plays, and what it does and does not do. */
import { type AiRace, type AiRole, type AiScriptView, type AiView, part } from "../bridge/index.ts";
import {
  CheckRow,
  Row,
  Rows,
  Section,
  SelectRow,
  TextButton,
  TextRow,
  t,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { Names } from "./rows.ts";
import TypeButton from "./TypeButton.svelte";
import { options, raceNames, races, roles } from "./texts.ts";

let { editor, ai }: { editor: AiEditor; ai: AiView } = $props();

const messages = part("ai");
const names = $derived(new Names(ai, editor.lists));
const raceOptions = races.map((of) => ({ of, name: raceNames[of] }));

const { script } = $derived(ai);
const starters = $derived(editor.files.starters);

function scriptText({ state, problem }: AiScriptView): string {
  if (state === "other") return [t("ai.scriptOther"), problem].filter(Boolean).join(" ");
  if (state === "old") return t("ai.scriptOld", { problem: problem ?? "" });
  return problem ?? t("ai.scriptNone");
}

/** Gives the AI another race. That is asked about first, unless the settings have it ask nothing. */
function askRace(race: AiRace): unknown {
  if (!settings.confirm) return editor.setRace(race);
  if (race !== ai.entry.race) editor.here.race = race;
}

const setRole = (role: AiRole, code: string) =>
  editor.change((id) => messages.setRole({ id, role, code }));
</script>

<div class="flex max-w-[640px] flex-col gap-4">
  <Section title={t("ai.section.general")}>
    <Rows wide>
      <TextRow
        label={t("ai.name")}
        value={ai.entry.name}
        onset={(name) => editor.change((id) => messages.setName({ id, name }))}
      />
      <SelectRow label={t("ai.race")} options={raceOptions} value={ai.entry.race} onpick={askRace} />
      {#if script}
        <TextRow label={t("ai.file")} value={ai.entry.id} onset={editor.files.setPath} />
      {:else}
        <Row label={t("ai.file")}>
          <span class="font-mono text-mono text-muted wrap-anywhere">{ai.entry.id}</span>
        </Row>
      {/if}
    </Rows>
  </Section>
  {#if script}
    <Section title={t("ai.script")}>
      <Rows wide>
        <Row label={t("ai.scriptFile")}>
          <div class="flex min-w-0 flex-1 flex-col items-start gap-1">
            <span class="font-mono text-mono text-muted wrap-anywhere">{script.path}</span>
            {#if script.state !== "made"}
              <p class="m-0 text-warning">{scriptText(script)}</p>
            {/if}
            {#if (script.state === "none" || script.state === "other") && !script.problem}
              <TextButton onclick={editor.files.writeScript}>{t("ai.scriptMake")}</TextButton>
            {/if}
          </div>
        </Row>
        <Row label={t("ai.starters")}>
          <span class={starters?.length ? "text-normal" : "text-muted"}>
            {starters?.length === 0 ? t("ai.noStarters") : (starters ?? []).join(", ")}
          </span>
        </Row>
      </Rows>
    </Section>
  {/if}
  {#if ai.entry.race === "custom"}
    <Section title={t("ai.roles")}>
      <Rows wide>
        {#each roles as { of, name } (of)}
          <Row label={name}>
            <TypeButton
              {editor}
              label={name}
              look={names.of("unit", ai[of])}
              kinds={["unit"]}
              onpick={({ entry }) => void setRole(of, entry.id)}
            />
          </Row>
        {/each}
      </Rows>
    </Section>
  {/if}
  <Section title={t("ai.options")}>
    <div class="grid grid-cols-[repeat(auto-fill,minmax(180px,1fr))] gap-x-4 gap-y-1">
      {#each options as { of, name, hint } (of)}
        <div title={hint}>
          <CheckRow
            {name}
            on={ai.options.includes(of)}
            onchange={(on) => editor.change((id) => messages.setOption({ id, option: of, on }))}
          />
        </div>
      {/each}
    </div>
  </Section>
</div>
