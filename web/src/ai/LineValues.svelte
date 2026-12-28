<script lang="ts">
/** The values of one line of an AI's lists. Each change is sent at once. */
import {
  type AiBuildLine,
  type AiHarvestLine,
  type AiList,
  type AiTargetLine,
  type AiUnitLine,
  type AiView,
  type AiWaveLine,
  aiRules,
  part,
} from "../bridge/index.ts";
import { TextButton, t, tCount } from "../controls/index.ts";
import type { Listed } from "../lists/index.ts";
import {
  NumberValue,
  SelectValue,
  SwitchValue,
  TextValue,
  ValueRow,
  ValueSection,
} from "../values/index.ts";
import AskedValues from "./AskedValues.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import { expansionPick, newTarget, typePicks } from "./offers.ts";
import { asksText, type Names, resourceNames } from "./rows.ts";
import TypeButton from "./TypeButton.svelte";
import {
  quantities,
  quantityFrom,
  quantityNames,
  quantityOf,
  targetNames,
  targets,
  towns,
} from "./texts.ts";

type Props = { editor: AiEditor; ai: AiView; names: Names; list: AiList; line: number };

let { editor, ai, names, list, line: index }: Props = $props();

const messages = part("ai");

const group = $derived(editor.groupIndex);
const build = $derived(list === "builds" ? ai.builds[index] : undefined);
const harvest = $derived(list === "harvests" ? ai.harvests[index] : undefined);
const target = $derived(list === "targets" ? ai.targets[index] : undefined);
const inGroup = $derived(list === "units" ? ai.groups[group]?.units[index] : undefined);
const wave = $derived(list === "waves" ? ai.waves[index] : undefined);
const own = $derived(list === "groups" ? ai.groups[index] : undefined);
const condition = $derived(list === "conditions" ? ai.conditions[index] : undefined);
const { asked, when } = $derived(editor.condition);
/** The condition with a name that the line has. */
const named = $derived(when && ai.conditions.find(({ id }) => id === when.condition));

/** What becomes of a line, from how it is by then. */
type Change<Line> = Partial<Line> | ((now: Line) => Partial<Line>);

/** The line as the edits on their way leave it. The core gets all of a line, and `ai` has those only later. */
let latest: object | null = null;
let onTheirWay = 0;

async function send<Line extends object>(
  line: Line,
  change: Change<Line>,
  set: (id: string, line: Line) => Promise<unknown>,
): Promise<void> {
  const now = (latest ?? line) as Line;
  const next = { ...now, ...(typeof change === "function" ? change(now) : change) };
  latest = next;
  onTheirWay++;
  const taken = await editor.change((id) => set(id, next));
  onTheirWay--;
  if (!taken || onTheirWay === 0) latest = null;
}

const setBuild = (line: AiBuildLine, change: Change<AiBuildLine>) =>
  send(line, change, (id, line) => messages.setBuild({ id, index, line }));
const setHarvest = (line: AiHarvestLine, change: Change<AiHarvestLine>) =>
  send(line, change, (id, line) => messages.setHarvest({ id, index, line }));
const setTarget = (line: AiTargetLine, change: Change<AiTargetLine>) =>
  send(line, change, (id, line) => messages.setTarget({ id, index, line }));
const setUnit = (line: AiUnitLine, change: Change<AiUnitLine>) =>
  send(line, change, (id, line) => messages.setUnit({ id, group, index, line }));
const setWave = (line: AiWaveLine, change: Change<AiWaveLine>) =>
  send(line, change, (id, line) => messages.setWave({ id, index, line }));

function setWhen(condition: number): void {
  const { place } = editor;
  if (place) void editor.change((id) => messages.setWhen({ id, place, index, condition }));
}

/** Gives a group or a condition another name. A blank one leaves it, as in the contents, and the box shows the name again. */
const setName = (name: string, set: (id: string) => Promise<unknown>) =>
  name.trim() ? editor.change(set) : Promise.resolve(true);

function pickBuild(line: AiBuildLine, { kind, entry }: Listed): void {
  if (entry.id === expansionPick) void setBuild(line, { kind: "expansion", code: "" });
  else void setBuild(line, { kind: kind === "upgrade" ? "upgrade" : "unit", code: entry.id });
}

const picks = $derived(typePicks(editor.lists, names, editor.types, list === "units"));

const resources = Object.entries(resourceNames).map(([of, name]) => ({
  of: of as AiHarvestLine["resource"],
  name,
}));
const kinds = targets.map((of) => ({ of, name: targetNames[of] }));
const ways = quantities.map((of) => ({ of, name: quantityNames[of] }));
const groups = $derived(ai.groups.map(({ id, name }) => ({ of: id, name })));

// How many workers: all, all that are in no attack, or a number, which starts at one.
const workerWays = [
  { of: aiRules.allWorkers, name: t("ai.workers.all") },
  { of: aiRules.workersNotAttacking, name: t("ai.workers.notAttacking") },
  { of: 1, name: t("ai.workers.number") },
];

const whens = $derived([
  { of: aiRules.always, name: t("ai.always") },
  { of: aiRules.ownCondition, name: t("ai.own") },
  ...ai.conditions.map(({ id, name }) => ({ of: id, name })),
]);

const nothing = { of: "", name: t("ai.asksNothing") };
const asking = $derived([
  nothing,
  ...editor.condition.functions.map(({ name, title }) => ({ of: name, name: title })),
]);
</script>

<ValueSection
  title={own?.name ?? condition?.name ?? t("ai.line", { number: index + 1 })}
  note={build
    ? `${t("ai.column.total")}: ${build.count}`
    : condition
      ? `${t("ai.used")} ${tCount("ai.uses", condition.uses)}`
      : ""}
  folding={editor.folding}
  key="line"
>
  <fieldset class="contents" disabled={editor.readOnly}>
    {#if build}
      {@const { line } = build}
      <ValueRow label={t("ai.type")}>
        <TypeButton
          asValue
          {editor}
          label={t("ai.type")}
          look={line.kind === "expansion" ? names.expansion() : names.of(line.kind, line.code)}
          kinds={["unit", "upgrade"]}
          {...picks}
          onpick={(picked) => pickBuild(line, picked)}
        />
      </ValueRow>
      <SelectValue
        label={t("ai.town")}
        options={towns}
        value={line.town}
        onpick={(town) => setBuild(line, { town })}
      />
    {:else if harvest}
      {@const { line } = harvest}
      <SelectValue
        label={t("ai.resource")}
        options={resources}
        value={line.resource}
        onpick={(resource) => setHarvest(line, { resource })}
      />
      <SelectValue
        label={t("ai.workers")}
        options={workerWays}
        value={line.workers < 0 ? line.workers : 1}
        onpick={(workers) => (workers < 0 || line.workers < 0) && setHarvest(line, { workers })}
      />
      {#if line.workers >= 0}
        <NumberValue
          label={t("ai.count")}
          value={line.workers}
          least={0}
          most={aiRules.mostUnits}
          whole
          onset={(workers) => setHarvest(line, { workers })}
        />
      {/if}
      <SelectValue
        label={t("ai.town")}
        options={towns}
        value={line.town}
        onpick={(town) => setHarvest(line, { town })}
      />
    {:else if target}
      {@const { line } = target}
      <SelectValue
        label={t("ai.kind")}
        options={kinds}
        value={line.kind}
        onpick={(kind) => setTarget(line, newTarget(kind))}
      />
      {#if line.kind === "creepCamp"}
        <NumberValue
          label={t("ai.from")}
          value={line.from}
          least={0}
          most={aiRules.mostUnits}
          whole
          onset={(from) => setTarget(line, (now) => ({ from, to: Math.max(from, now.to) }))}
        />
        <NumberValue
          label={t("ai.to")}
          value={line.to}
          least={0}
          most={aiRules.mostUnits}
          whole
          onset={(to) => setTarget(line, (now) => ({ to, from: Math.min(to, now.from) }))}
        />
        <SwitchValue
          label={t("ai.flyers")}
          on={line.flyers}
          onset={(flyers) => setTarget(line, { flyers })}
        />
      {/if}
    {:else if inGroup}
      {@const { line } = inGroup}
      {@const quantity = quantityOf(line)}
      <ValueRow label={t("ai.type")}>
        <TypeButton
          asValue
          {editor}
          label={t("ai.type")}
          look={names.of("unit", line.code)}
          kinds={["unit"]}
          {...picks}
          onpick={({ entry }) => void setUnit(line, { code: entry.id })}
        />
      </ValueRow>
      <SelectValue
        label={t("ai.quantity")}
        options={ways}
        value={quantity}
        onpick={(way) => way !== quantity && setUnit(line, (now) => quantityFrom(now, way))}
      />
      {#if quantity === "fixed"}
        <NumberValue
          label={t("ai.count")}
          value={line.min}
          least={0}
          most={aiRules.mostUnits}
          whole
          onset={(count) => setUnit(line, { min: count, max: count })}
        />
      {:else}
        {#if quantity === "atLeast" || quantity === "range"}
          <NumberValue
            label={t("ai.min")}
            value={line.min}
            least={0}
            most={quantity === "range" ? line.max - 1 : aiRules.mostUnits}
            whole
            onset={(min) => setUnit(line, { min })}
          />
        {/if}
        {#if quantity === "range"}
          <NumberValue
            label={t("ai.max")}
            value={line.max}
            least={line.min + 1}
            most={aiRules.mostUnits}
            whole
            onset={(max) => setUnit(line, { max })}
          />
        {:else if quantity === "allBut"}
          <NumberValue
            label={t("ai.count")}
            value={line.max}
            least={0}
            most={aiRules.mostUnits}
            whole
            onset={(max) => setUnit(line, { max })}
          />
        {/if}
      {/if}
    {:else if wave}
      {@const { line } = wave}
      <SelectValue
        label={t("ai.group")}
        options={groups}
        value={line.group}
        missing={t("ai.noGroup")}
        onpick={(group) => setWave(line, { group })}
      />
      <NumberValue
        label={t("ai.delay")}
        value={line.delay}
        least={0}
        most={aiRules.mostSeconds}
        whole
        onset={(delay) => setWave(line, { delay })}
      />
    {:else if own}
      <TextValue
        label={t("ai.name")}
        value={own.name}
        onset={(name) => setName(name, (id) => messages.setGroupName({ id, index, name }))}
      />
      <ValueRow label={t("ai.column.units")}>
        <TextButton onclick={() => editor.openGroup(index)}>{t("ai.openGroup")}</TextButton>
      </ValueRow>
    {:else if condition}
      <TextValue
        label={t("ai.name")}
        value={condition.name}
        onset={(name) => setName(name, (id) => messages.setConditionName({ id, index, name }))}
        box={editor.condition.nameBox}
      />
    {/if}
    {#if when}
      <SelectValue
        label={t("ai.when")}
        options={whens}
        value={when.condition}
        onpick={setWhen}
      />
    {/if}
    {#if asked}
      <SelectValue
        label={t("ai.asks")}
        options={asking}
        value={asked.asks?.name ?? ""}
        missing={asked.asks?.title ?? ""}
        onpick={editor.condition.setFunction}
      />
    {/if}
    {#if named}<p class="m-0 px-2 py-1.5 text-muted wrap-anywhere">{asksText(named.asks)}</p>{/if}
  </fieldset>
</ValueSection>
{#if asked?.asks}
  <div class="flex min-h-[240px] flex-1 flex-col px-2 pt-2">
    <AskedValues {editor} asks={asked.asks} />
  </div>
{/if}
