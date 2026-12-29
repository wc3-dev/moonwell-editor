import { readFileSync } from "node:fs";
import { svelte } from "@sveltejs/vite-plugin-svelte";
import UnoCSS from "unocss/vite";
import { defineConfig, type Plugin } from "vite";
import { carriesNotices, notesPackages } from "./tools/notices.ts";

/** Puts the bridge's id into the built page, so the app can refuse a page made for another bridge than its core. */
const carriesBridge: Plugin = {
  name: "carries-bridge",
  apply: "build",
  generateBundle() {
    const source = readFileSync("node_modules/@wc3-dev/moonwell-editor-bridge/bridge.id");
    this.emitFile({ type: "asset", fileName: "bridge.id", source });
  },
};

export default defineConfig({
  // The built page's links are relative, so it loads from whatever address the app gives its folder.
  base: "./",
  plugins: [UnoCSS(), svelte(), carriesBridge, carriesNotices],
  // Monaco's parts import VS Code's interface from two packages, which have to be one, and its workers are modules.
  resolve: { dedupe: ["vscode"] },
  worker: { format: "es", plugins: () => [notesPackages()] },
  // The development host answers only the page at this address.
  server: {
    port: 5173,
    strictPort: true,
    fs: { allow: [".", "../moonwell-editor-core/contract"] },
  },
});
