/**
 * Monaco in its extended mode, on VS Code's own services (mdlsvensson, 2026-11-01). VS Code's extension brings Lua. JASS comes in
 * as an extension of the editor's own, with Drake53's grammar (language-jass, MIT), and so do the code themes. A language
 * server can join later, through monaco-languageclient.
 */
import "@codingame/monaco-vscode-lua-default-extension";
import extensionHost from "@codingame/monaco-vscode-api/workers/extensionHost.worker?worker&url";
import { updateUserConfiguration } from "@codingame/monaco-vscode-configuration-service-override";
import editorService from "@codingame/monaco-vscode-editor-api/esm/vs/editor/editor.worker.js?worker&url";
import textMate from "@codingame/monaco-vscode-textmate-service-override/worker?worker&url";
import { MonacoVscodeApiWrapper } from "monaco-languageclient/vscodeApiWrapper";
import { useWorkerFactory, Worker } from "monaco-languageclient/workerFactory";
import type { CodeTheme } from "../../settings/index.ts";
import jassConfiguration from "./jass.language-configuration.json?raw";
import jassGrammar from "./jass.tmLanguage.json?raw";
import { themeExtension, themeName } from "./themes.ts";

// The package has these too, but by addresses that Vite's server does not find.
const workerAt = (address: string) => () => new Worker(address, { type: "module" });
const workerLoaders = {
  editorWorkerService: workerAt(editorService),
  extensionHostWorkerMain: workerAt(extensionHost),
  TextMateWorker: workerAt(textMate),
};

const settingsOf = (theme: CodeTheme) =>
  JSON.stringify({
    "workbench.colorTheme": themeName(theme),
    "editor.bracketPairColorization.enabled": false,
  });

/** Starts Monaco, which a page can do once. Its menus go in the element. */
export async function startMonaco(element: HTMLElement, theme: CodeTheme): Promise<void> {
  const themes = await themeExtension();
  const about = { publisher: "moonwell", version: "1.0.0", engines: { vscode: "*" } };
  const wrapper = new MonacoVscodeApiWrapper({
    $type: "extended",
    viewsConfig: { $type: "EditorService", htmlContainer: element },
    userConfiguration: { json: settingsOf(theme) },
    monacoWorkerFactory: (logger) => useWorkerFactory({ workerLoaders, logger }),
    extensions: [
      {
        config: {
          ...about,
          name: "moonwell-jass",
          contributes: {
            languages: [
              {
                id: "jass",
                aliases: ["JASS"],
                extensions: [".j"],
                configuration: "./language-configuration.json",
              },
            ],
            grammars: [
              { language: "jass", scopeName: "source.jass", path: "./jass.tmLanguage.json" },
            ],
          },
        },
        filesOrContents: new Map([
          ["/language-configuration.json", jassConfiguration],
          ["/jass.tmLanguage.json", jassGrammar],
        ]),
      },
      {
        config: {
          ...about,
          name: "moonwell-code-themes",
          contributes: { themes: themes.contributes },
        },
        filesOrContents: themes.files,
      },
    ],
  });
  await wrapper.start();
}

/** Colours Monaco in a code theme. */
export function setMonacoTheme(theme: CodeTheme): Promise<void> {
  return updateUserConfiguration(settingsOf(theme));
}
