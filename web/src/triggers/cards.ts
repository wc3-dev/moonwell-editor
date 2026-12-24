import { createContext } from "svelte";
import type { FunctionDrag } from "./drag.svelte.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

/** What a card has of the grid it is on: Svelte Flow hands a card only its own data. */
export type CardGrid = {
  readonly editor: TriggerEditor;
  readonly drag: FunctionDrag;
  /** How large the grid is drawn. */
  readonly zoom: number;
  fold(id: number, folded: boolean): void;
};

export const [cardGrid, setCardGrid] = createContext<CardGrid>();
