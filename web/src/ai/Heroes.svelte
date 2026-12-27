<script lang="ts">
/** The heroes of an AI: which there are, how often each order they are trained in comes, and what each learns. */
import { type AiView, part } from "../bridge/index.ts";
import { NumberInput, Section, Select, TextButton, t } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import LookIcon from "./LookIcon.svelte";
import { heroPicks } from "./offers.ts";
import { Names } from "./rows.ts";
import TypeButton from "./TypeButton.svelte";
import { heroNames } from "./texts.ts";

let { editor, ai }: { editor: AiEditor; ai: AiView } = $props();

const messages = part("ai");
const names = $derived(new Names(ai, editor.lists));
const looks = $derived(ai.heroes.map(({ code }) => names.of("unit", code)));
const picks = $derived(heroPicks(editor.lists, editor.types));
const places = Object.values(heroNames);

const abilitiesOf = (hero: number) =>
  // The list of a map from elsewhere can have one twice.
  [...new Set(ai.heroes[hero]?.abilities)].map((id) => ({
    value: id,
    label: names.of("ability", id).name,
  }));
const orderText = (heroes: number[]) => heroes.map((hero) => looks[hero]?.name).join(", ");
</script>

{#snippet ability(id: string)}
  {@const { icon } = names.of("ability", id)}
  {#if icon}<Picture path={icon} class="size-4" />{/if}
{/snippet}

<div class="flex max-w-[960px] flex-col gap-4">
  <Section title={t("ai.trainingOrder")}>
    <div class="grid max-w-[640px] grid-cols-[repeat(3,minmax(0,1fr))_72px] items-center gap-x-3 gap-y-1">
      {#each places as place (place)}<span class="text-small text-muted">{place}</span>{/each}
      <span class="text-small text-muted">{t("ai.chance")}</span>
      {#each ai.orders as { heroes, chance }, order (order)}
        {#each heroes as hero, place (place)}
          {@const look = looks[hero]}
          <span class="flex min-w-0 items-center gap-1.5 {chance === 0 ? 'text-faint' : ''}">
            {#if look}<LookIcon {look} /><span class="truncate">{look.name}</span>{/if}
          </span>
        {/each}
        <NumberInput
          label={t("ai.chanceOf", { order: orderText(heroes) })}
          value={chance}
          least={0}
          most={100}
          whole
          onset={(chance) => editor.change((id) => messages.setChance({ id, order, chance }))}
        />
      {/each}
    </div>
  </Section>
  {#each ai.heroes as { code, skills }, hero (hero)}
    {@const name = looks[hero]?.name ?? ""}
    <Section title={name} heading={false}>
      <div class="flex flex-col gap-1.5 border-t border-line-faint pt-3">
        <div class="w-[240px]">
          <TypeButton
            {editor}
            label={t("ai.heroesUsed")}
            look={names.of("unit", code)}
            kinds={["unit"]}
            first={picks}
            onpick={({ entry }) =>
              void editor.change((id) => messages.setHero({ id, hero, code: entry.id }))}
          />
        </div>
        {#if code}
          <div class="grid grid-cols-[36px_repeat(3,minmax(0,1fr))] items-center gap-x-2 gap-y-0.5">
            <span class="text-small text-muted">{t("ai.level")}</span>
            {#each places as place, at (place)}
              <span class="flex h-[22px] items-center gap-2 text-small text-muted">
                <span class="min-w-0 flex-1 truncate">{t("ai.asPlace", { place })}</span>
                {#if at > 0}
                  <TextButton
                    onclick={() =>
                      editor.change((id) => messages.sameSkills({ id, hero, place: at, from: 0 }))}
                  >
                    {t("ai.sameAs", { place: places[0] ?? "" })}
                  </TextButton>
                {/if}
              </span>
            {/each}
            {#each skills[0] as _, level (level)}
              <span class="text-muted">{level + 1}</span>
              {#each places as place, at (place)}
                <Select
                  label={t("ai.skillOf", { hero: name, place, level: level + 1 })}
                  options={abilitiesOf(hero)}
                  value={skills[at]?.[level] ?? ""}
                  missing={names.of("ability", skills[at]?.[level] ?? "").name}
                  disabled={editor.readOnly}
                  leading={ability}
                  onpick={(code) =>
                    editor.change((id) =>
                      messages.setSkill({ id, hero, place: at, level, code }))}
                />
              {/each}
            {/each}
          </div>
        {/if}
      </div>
    </Section>
  {/each}
</div>
