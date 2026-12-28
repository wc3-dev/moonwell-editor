<script lang="ts">
/**
 * The page about the editor (mdlsvensson, 2026-10-29): its version and those of what it runs on, for a bug report, and what
 * it is built with.
 */
import { Dialog, TextButton, t, tried } from "../controls/index.ts";
import Row from "./Row.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const about = $derived(shell.frame.about);
const game = $derived(shell.game.state?.game);

// What the core, the window and the page are built with, and the licence of each.
const libraries: [string, string][] = [
  ["War3Net", "MIT"],
  ["Pfim", "MIT"],
  ["WebView2", "BSD-3-Clause"],
  ["Svelte", "MIT"],
  ["Bits UI", "MIT"],
  ["UnoCSS", "MIT"],
  ["TipTap", "MIT"],
  ["ProseMirror", "MIT"],
  ["CodeMirror", "MIT"],
  ["Monaco Editor", "MIT"],
  ["monaco-vscode-api", "MIT"],
  ["monaco-languageclient", "MIT"],
  ["language-jass", "MIT"],
  ["xterm.js", "MIT"],
  ["war3-model", "MIT"],
  ["gl-matrix", "MIT"],
  ["dds-parser", "MIT"],
  ["jsonc-parser", "MIT"],
  ["tm-themes", "MIT"],
  ["Material Theme", "Apache-2.0"],
  ["Google Sans", "OFL-1.1"],
  ["Inter", "OFL-1.1"],
  ["JetBrains Mono", "OFL-1.1"],
];
</script>

<Dialog title={t("about.title")} oncancel={() => (shell.dialog = null)} focus={false}>
  <div class="mb-3 flex items-center gap-3">
    <img src="./logo.svg" alt="" class="size-10 shrink-0" />
    <div>
      <p class="m-0 text-title font-semibold text-normal">{t("window.app")} {about?.version ?? ""}</p>
      <p class="m-0 text-muted">{t("window.about")}</p>
    </div>
  </div>

  {#if about}<Row label={t("about.version")} value={about.version} mono />{/if}
  {#if game}<Row label={t("about.game")} value={game} mono />{/if}
  {#if about}
    <Row label={t("about.dotNet")} value={about.dotNet} mono />
    <Row label={t("about.webView")} value={about.browser ?? t("about.unknown")} mono />
  {/if}
  {#if about?.hasLog}
    <div class="flex items-center gap-3 py-0.5">
      <span class="w-32 shrink-0 text-muted">{t("about.log")}</span>
      <TextButton onclick={() => void tried(shell, shell.frame.showLog)}>{t("about.openLog")}</TextButton>
    </div>
  {/if}

  <h3 class="m-0 mt-2.5 mb-[3px] font-semibold text-normal">{t("about.builtWith")}</h3>
  <ul class="m-0 grid list-none grid-cols-2 gap-x-6 gap-y-0.5 p-0">
    {#each libraries as [name, licence] (name)}
      <li class="flex justify-between gap-2">
        {name}
        <span class="font-mono text-mono text-faint">{licence}</span>
      </li>
    {/each}
  </ul>

  <p class="mt-4 mb-0 text-faint">{t("about.blizzard")}</p>
</Dialog>
