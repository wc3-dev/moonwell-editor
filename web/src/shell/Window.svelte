<script lang="ts">
/**
 * The whole page: the top bar, the areas of the page that shows or the start page, and the status bar.
 */
import { flushSync } from "svelte";
import {
  type Command,
  closeMenus,
  dialogHasKeys,
  dialogOpen,
  SettingsWindow,
  sendTyped,
  t,
} from "../controls/index.ts";
import { currentCodeTheme, currentTheme, putOnCode, settings } from "../settings/index.ts";
import About from "./About.svelte";
import AlphaNotice from "./AlphaNotice.svelte";
import { wear } from "./appearance.ts";
import JoinMaps from "./joinMaps/JoinMaps.svelte";
import { hasTextToCopy, inPopup, isOwn, keysOfPress, leftKeys, typingIn } from "./keys.ts";
import { LastTyped } from "./lastTyped.ts";
import NewMap from "./NewMap.svelte";
import Palette from "./Palette.svelte";
import Questions from "./Questions.svelte";
import StatusBar from "./StatusBar.svelte";
import SubjectView from "./SubjectView.svelte";
import type { EditorShell } from "./shell.svelte.ts";
import TopBar from "./TopBar.svelte";
import Workspace from "./Workspace.svelte";

let { shell }: { shell: EditorShell } = $props();

const title = $derived(
  shell.map
    ? t("window.title", { path: shell.map.info.path, app: t("window.app") })
    : t("window.app"),
);

// Before the page is there: it never shows in other colours than the theme's.
$effect.pre(() => wear(currentTheme(), shell.frame));
$effect(() => putOnCode(currentCodeTheme()));
$effect(() => shell.frame.scale(settings.scale));
$effect(() => void shell.frame.appear());

const lastTyped = new LastTyped();
/** What the mouse was pressed on last. */
let pressed: EventTarget | null = null;

/** Whether a command's keys are those of the box that has the cursor. */
function isOfBox({ boxHasIt }: Command, target: EventTarget | null): boolean {
  if (!boxHasIt || !typingIn(target)) return false;
  return boxHasIt !== "typed" || lastTyped.isIn(target);
}

/** The command a key press stands for; undefined for none, and for a key of what has the focus. */
function commandOf(event: KeyboardEvent): Command | undefined {
  const { target } = event;
  const key = keysOfPress(event).find((key) => shell.commandOf(key));
  const command = key && shell.commandOf(key);
  if (!command || isOwn(target, key)) return undefined;
  if (isOfBox(command, target)) return undefined;
  if (command.panelHasIt && inPopup(target)) return undefined;
  return key === "Ctrl+C" && hasTextToCopy(getSelection(), pressed) ? undefined : command;
}

/** Has a key do what a click on its command's button does: what is typed goes first, and a menu that is open closes. */
function run(event: KeyboardEvent, command: Command): void {
  // The browser has its own use for some, such as saving the page.
  event.preventDefault();
  if (event.repeat && command.once) return;
  lastTyped.forget();
  if (!shell.canRun(command)) return;
  sendTyped();
  // The focus is back where it was then, for what the command opens.
  flushSync(closeMenus);
  void command.run();
}

/** Whether a command is among those named by what leaves their keys to the window. */
const isLeft = ({ id }: Command, left: string[]): boolean =>
  left.includes(id) || (left.includes("pages") && shell.pages.some(({ page }) => page.id === id));

/** What takes every key, such as a terminal, sees only those that are not the window's. */
function onkeydowncapture(event: KeyboardEvent): void {
  if (event.key === "Enter" && !event.isComposing) lastTyped.entered();
  const left = leftKeys(event.target);
  if (left === null || dialogOpen()) return;
  const command = commandOf(event);
  if (!command || (left && !isLeft(command, left.split(" ")))) return;
  event.stopPropagation();
  run(event, command);
}

/** Whether a key has the browser undo or redo in another box than the one with the focus, which can be under the dialog. */
function stepsElsewhere(event: KeyboardEvent): boolean {
  const { target } = event;
  const keys = keysOfPress(event);
  // The browser has these itself, whatever the keys of the commands are.
  if (keys.includes("Ctrl+Z")) return !lastTyped.isIn(target);
  return ["Ctrl+Y", "Ctrl+Shift+Z"].some((key) => keys.includes(key)) && !lastTyped.canRedo(target);
}

function onkeydown(event: KeyboardEvent): void {
  const { target } = event;
  if (event.defaultPrevented) return;
  // An open dialog has the keys, but for the window of the settings.
  if (dialogHasKeys()) {
    if (stepsElsewhere(event)) event.preventDefault();
    return;
  }
  if (leftKeys(target) !== null) return;
  // A button clicked last would show its focus ring from now on.
  if (event.key === "Escape" && target instanceof HTMLButtonElement) target.blur();
  const command = commandOf(event);
  if (command) run(event, command);
  else if (dialogOpen() && stepsElsewhere(event)) event.preventDefault();
}

/** The mouse's buttons for back and forward. */
function onmouseup(event: MouseEvent): void {
  if (event.button !== 3 && event.button !== 4) return;
  event.preventDefault();
  if (!dialogOpen()) shell.walk(event.button === 3 ? -1 : 1);
}
</script>

<svelte:head><title>{title}</title></svelte:head>

<!-- A page that goes sends what is typed first. -->
<svelte:window
  {onkeydowncapture}
  {onkeydown}
  {onmouseup}
  onfocusincapture={lastTyped.forget}
  onbeforeinputcapture={lastTyped.types}
  oninputcapture={lastTyped.typed}
  onpointerdowncapture={(event) => {
    pressed = event.target;
    lastTyped.pressed(event);
  }}
  onbeforeunload={sendTyped}
  oncontextmenu={(event) => {
    // An editor of code and a terminal have a text box of their own for it, which a terminal puts under the pointer only now.
    if (!typingIn(event.target)) event.preventDefault();
  }}
/>

<div class="grid h-full grid-cols-1 grid-rows-[30px_minmax(0,1fr)_26px]">
  <TopBar {shell} />
  <Workspace {shell} />
  <StatusBar {shell} />
</div>

{#if shell.dialog === "settings"}
  <SettingsWindow
    tabs={shell.settingsTabs}
    tab={shell.settingsTab}
    ontab={shell.showSettings}
    oncancel={() => shell.showSettings(null)}
  />
{:else if shell.dialog === "about"}
  <About {shell} />
{:else if shell.dialog === "alpha"}
  <AlphaNotice onclose={() => (shell.dialog = null)} />
{:else if shell.dialog === "palette"}
  <Palette {shell} />
{:else if shell.dialog === "newMap"}
  <NewMap {shell} />
{:else if shell.dialog === "joinMaps"}
  <JoinMaps {shell} />
{/if}
<div class="contents" inert={shell.session.opening}>
  {#each shell.subjects as { dialogs }, at (at)}
    {#if dialogs}<SubjectView view={dialogs} />{/if}
  {/each}
</div>
<Questions session={shell.session} />
