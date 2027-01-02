/**
 * The keys of the editor's commands (mdlsvensson, 2026-10-27): those out of the box, or those the user has given them. The first
 * are the ones most editors of today share (mdlsvensson, 2026-12-27). Only what differs from them is in `hotkeys.json`, by the
 * command's id.
 */
import type { Command } from "../controls/index.ts";
import { hotkeyIds, hotkeysFile, type Problem } from "../settings/index.ts";

const areKeys = (value: unknown): value is string[] =>
  Array.isArray(value) && value.every((key) => typeof key === "string");

const same = (a: string[], b: string[]) =>
  a.length === b.length && a.every((key, at) => key === b[at]);

/** Whether the user's file says what keys a command has, and not only what they are out of the box. */
export const areOfUser = ({ id }: Command): boolean => areKeys(hotkeysFile.values[id]);

/** A command's keys. An empty list is none. */
export function keysOf({ id, keys }: Command): string[] {
  const own = hotkeysFile.values[id];
  return areKeys(own) ? own : keys;
}

/** Whether a command has other keys than out of the box. */
export function hasOwnKeys(command: Command): boolean {
  return !same(keysOf(command), command.keys);
}

/** Gives a command other keys. */
export function setKeys(command: Command, keys: string[]): void {
  hotkeysFile.change({ [command.id]: same(keys, command.keys) ? undefined : keys });
}

/** Gives commands their keys out of the box back. */
export function resetKeys(commands: Command[]): void {
  hotkeysFile.change(Object.fromEntries(commands.map(({ id }) => [id, undefined])));
}

/**
 * What is wrong with `hotkeys.json`: why it cannot be read, else each key of it that is no command, or is no list of keys.
 * An id of a command this version does not have, but the file's schema does, is no mistake.
 */
export function hotkeyProblems(commands: Command[]): Problem[] {
  const { broken, values } = hotkeysFile;
  if (broken) return [broken];
  const known = new Set([...hotkeyIds, ...commands.map(({ id }) => id)]);
  return Object.entries(values).flatMap(([key, value]): Problem[] => {
    if (key === "$schema" || (known.has(key) && areKeys(value))) return [];
    const code = known.has(key) ? "badValue" : "unknownKey";
    return [{ code, key, line: hotkeysFile.lineOf(key) }];
  });
}
