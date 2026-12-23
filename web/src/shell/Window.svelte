<script lang="ts">
/** The whole page: the header, the page of a subject (the start page while no map is open) and the status bar. */
import { sendTyped, t } from "../controls/index.ts";
import Header from "./Header.svelte";
import { keyOf, typingIn } from "./keys.ts";
import Questions from "./Questions.svelte";
import StartPage from "./StartPage.svelte";
import StatusBar from "./StatusBar.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const title = $derived(
  shell.map
    ? t("window.title", { path: shell.map.info.path, app: t("window.app") })
    : t("window.app"),
);

function onkeydown(event: KeyboardEvent): void {
  // An open dialog has the keys.
  if (event.defaultPrevented || shell.session.question) return;
  const key = keyOf(event);
  const command = key && shell.commandOf(key);
  if (!command || (command.boxHasIt && typingIn(event.target))) return;
  // The browser has its own use for some, such as saving the page.
  event.preventDefault();
  if (command.ready?.() ?? true) command.run();
}
</script>

<svelte:head><title>{title}</title></svelte:head>

<!-- A page that goes sends what is typed first. The app's window raises this event too, before it closes. -->
<svelte:window
  {onkeydown}
  onbeforeunload={sendTyped}
  oncontextmenu={(event) => {
    if (!typingIn(event.target)) event.preventDefault();
  }}
/>

<div class="grid h-full grid-cols-1 grid-rows-[30px_1fr_22px]">
  <Header {shell} />
  {#if shell.map && shell.current}
    {@const { view: View, props } = shell.current.page}
    <div class="min-h-0"><View {...props} /></div>
  {:else}
    <StartPage {shell} />
  {/if}
  <StatusBar {shell} />
</div>

<Questions session={shell.session} />
