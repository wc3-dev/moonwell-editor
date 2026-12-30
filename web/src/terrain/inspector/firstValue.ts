import type { Attachment } from "svelte/attachments";
import type { TerrainEditor } from "../terrain.svelte.ts";

/** Puts the cursor in the first of some values, once the user asks for them (`TerrainEditor.asksValues`). */
export const firstValue =
  (editor: TerrainEditor): Attachment<HTMLElement> =>
  (element) => {
    if (!editor.asksValues) return;
    editor.asksValues = false;
    const first = element.querySelector<HTMLElement>("input:not([type=checkbox]), [role=combobox]");
    first?.focus();
    if (first instanceof HTMLInputElement) first.select();
  };
