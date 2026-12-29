import type { GivenValue, MapClick } from "../bridge/index.ts";
import type { MapBeside, MapPick, Pointed, Shell, View } from "../controls/index.ts";
import { t } from "../controls/index.ts";
import { remember, remembered } from "../settings/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { functionWith } from "./functions.ts";
import { noSpots, type Spots, spotsOfFunction, spotsOfValue } from "./spots.ts";

const anything: readonly MapPick[] = ["unit", "item", "destructable", "camera", "region"];

/**
 * The map beside a trigger. It shows what the line in hand is about, and a click on it gives the value that is open, puts a name in
 * the line that is written, or else begins a new action with what is clicked.
 */
export class TriggerMap implements MapBeside {
  readonly #editor: TriggerEditor;
  readonly #shell: Pick<Shell, "mapBeside">;
  /** Whether it stays there. Else it comes only while the value that is open can be pointed at. */
  #stays = $state(remembered("mapBesideTriggers") === true);
  /** The value in the list that the user looks at. */
  #looked = $state.raw<GivenValue | null>(null);
  /** What a click where the mouse is would give the open value; "" for nothing. */
  preview = $state("");
  /** What could be clicked for the value before, until the core has said it of the one that is open. */
  #lastClicks: readonly MapClick[] = [];

  constructor(editor: TriggerEditor, shell: Pick<Shell, "mapBeside">) {
    this.#editor = editor;
    this.#shell = shell;
  }

  /** The map itself; null when no page has one. */
  readonly view: View | null = $derived.by(() => this.#shell.mapBeside?.(this) ?? null);

  get canShow(): boolean {
    return this.view !== null;
  }

  get stays(): boolean {
    return this.#stays;
  }

  readonly toggle = (): void => {
    this.#stays = !this.#stays;
    remember("mapBesideTriggers", this.#stays);
  };

  /** What a click gives the value that is open; none while none is. */
  readonly #clicks: readonly MapClick[] = $derived.by(() => {
    const { parameter } = this.#editor;
    if (parameter) {
      const choices = this.#editor.choicesOf(parameter.trigger, parameter.held.path);
      this.#lastClicks = choices?.clicks ?? this.#lastClicks;
    } else this.#lastClicks = [];
    return this.#lastClicks;
  });

  /** Whether the open value can be pointed at. */
  get asks(): boolean {
    return this.#clicks.length > 0;
  }

  /** Whether it shows now. */
  get shows(): boolean {
    return this.canShow && (this.#stays || this.asks);
  }

  get takes(): readonly MapPick[] {
    const { parameter, trigger, writing } = this.#editor;
    if (parameter) return this.#clicks.map(({ what }) => what);
    if (writing) return [...anything, "point"];
    return trigger ? anything : [];
  }

  /** The line in hand: the one with the open value, else the one that the keys are on. */
  readonly #function = $derived.by(() => {
    const { here, item, parameter } = this.#editor;
    const trigger = item && this.#editor.triggerOf(item.id);
    const id = (parameter && here.parameter?.function) ?? here.line;
    return trigger && id !== null ? functionWith(trigger, id) : null;
  });

  readonly #spots: Spots = $derived.by(() => {
    if (this.#looked) return spotsOfValue(this.#looked);
    return this.#function ? spotsOfFunction(this.#function) : noSpots;
  });

  get names(): readonly string[] {
    return this.#spots.names;
  }

  get spots(): Spots["spots"] {
    return this.#spots.spots;
  }

  get ghosts(): Spots["ghosts"] {
    return this.#spots.ghosts;
  }

  /** Shows a value that the open one could be; null for the one it is. */
  readonly look = (value: GivenValue | null): void => {
    this.#looked = value;
  };

  /** What the open value would say after a click. */
  #saysFor({ what, name, x, y }: Pointed): string {
    const click = this.#clicks.find((each) => each.what === what);
    if (!click) return "";
    return click.value
      ? click.text.replace("{name}", () => name)
      : t("triggers.map.point", { x, y });
  }

  saysOf(pointed: Pointed): string {
    if (this.#editor.parameter) return this.#saysFor(pointed);
    const { name, x, y } = pointed;
    if (this.#editor.writing) return name || t("triggers.map.point", { x, y });
    return t("triggers.map.actionWith", { name });
  }

  over(pointed: Pointed | null): void {
    this.preview = pointed && this.#editor.parameter ? this.#saysFor(pointed) : "";
  }

  async pick(pointed: Pointed): Promise<void> {
    const { functions, here, parameter, trigger, writing } = this.#editor;
    const { script, name, x, y } = pointed;
    if (parameter) {
      const click = this.#clicks.find(({ what }) => what === pointed.what);
      if (!click) return;
      const refused = click.value
        ? await functions.set(filled(click.value, pointed), "click")
        : await functions.setPoint(x, y);
      if (refused) this.#editor.warn(refused);
    } else if (writing) {
      writing.name(name || `${x}, ${y}`, script);
    } else if (trigger) {
      const lit = this.#function;
      if (lit?.kind === "action") functions.askUnder(trigger.id, lit);
      else functions.askNew(trigger.id, "action");
      here.writing?.name(name, script);
    }
  }
}

/** The value that a click gives, with what was clicked in the place that the core left for it. */
function filled(value: GivenValue, { script, typeId }: Pointed): GivenValue {
  if (value.inside) {
    const inside = value.inside.map((each) => each && filled(each, { script, typeId } as Pointed));
    return { ...value, inside };
  }
  if (value.value !== "") return value;
  return { ...value, value: value.kind === "value" ? typeId : script };
}
