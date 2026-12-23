/// <reference types="vite/client" />

declare module "*.svelte" {
  import type { Component } from "svelte";

  const component: Component;
  export default component;
}

interface ImportMetaEnv {
  /** Where the core's development host listens, when not at `localhost:5174`. */
  readonly VITE_CORE?: string;
}

/** What WebView2 gives the page: texts to and from the app. */
interface Window {
  chrome?: {
    webview?: {
      postMessage(text: string): void;
      addEventListener(type: "message", listener: (event: { data: unknown }) => void): void;
    };
  };
}
