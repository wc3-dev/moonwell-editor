import { EditedFile } from "./editedFile.svelte.ts";
import schema from "./schemas/hotkeys.schema.json";

/**
 * `hotkeys.json`: the keys of the commands that have others than out of the box, by the command's id (mdlsvensson,
 * 2026-11-02). The shell reads it, as only the shell knows the commands.
 */
export const hotkeysFile = new EditedFile("hotkeys.json");

/** Every id the file may have, by its schema. */
export const hotkeyIds = Object.keys(schema.properties).filter((id) => id !== "$schema");
