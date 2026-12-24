/**
 * What the editor remembers by itself, in `state.json` (mdlsvensson, 2026-11-02). The file is the editor's and not the
 * user's, so a value goes to the core as it changes, and the page never edits the text. The recent maps are in it too, but
 * those the core keeps.
 */
import { keepValue } from "./folder.ts";
import { parseObject } from "./jsonc.ts";

let memory = $state.raw<Record<string, unknown>>({});

/** Takes the text of `state.json`; one that cannot be read holds nothing. */
export function loadMemory(text: string | null): void {
  memory = parseObject(text).root;
}

/** What was kept by the name `key`; undefined for nothing. */
export function remembered(key: string): unknown {
  return memory[key];
}

/** Keeps a value for the next start. */
export function remember(key: string, value: unknown): void {
  memory = { ...memory, [key]: value };
  void keepValue(key, value);
}
