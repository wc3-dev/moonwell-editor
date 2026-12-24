import "./controls/base.css";
import "virtual:uno.css";
import { toApp, toDevelopmentHost } from "./bridge/index.ts";
import { startEditor } from "./editor.ts";

const webview = window.chrome?.webview;
const connection = webview
  ? toApp(webview)
  : toDevelopmentHost(import.meta.env.VITE_CORE ?? "localhost:5174");
void startEditor(connection, document.getElementById("app") as HTMLElement);
