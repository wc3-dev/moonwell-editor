<script module lang="ts">
import { defaultKeymap, history, historyKeymap, indentWithTab } from "@codemirror/commands";
import { bracketMatching } from "@codemirror/language";
import { EditorState } from "@codemirror/state";
import { EditorView, keymap, lineNumbers } from "@codemirror/view";

// The caret and the selection stay the browser's: CodeMirror's own are drawn from sizes that the grid's zoom changes.
const look = EditorView.theme(
  {
    "&": { height: "100%", backgroundColor: "var(--code-bg)", color: "var(--code-fg)" },
    "&.cm-focused": { outline: "none" },
    ".cm-scroller": { fontFamily: "var(--font-mono)", lineHeight: "1.45" },
    ".cm-content": { caretColor: "var(--code-fg)", padding: "3px 0", userSelect: "text" },
    ".cm-content ::selection": {
      backgroundColor: "var(--code-selection)",
      color: "var(--code-selected)",
    },
    ".cm-gutters": { backgroundColor: "transparent", border: "none", color: "var(--code-gutter)" },
    ".cm-lineNumbers .cm-gutterElement": { padding: "0 6px 0 5px" },
    "&.cm-focused .cm-matchingBracket": {
      backgroundColor: "var(--code-selection)",
      color: "var(--code-selected)",
    },
  },
  { dark: true },
);

const everyBox = [
  lineNumbers(),
  history(),
  bracketMatching(),
  EditorView.lineWrapping,
  keymap.of([indentWithTab, ...defaultKeymap, ...historyKeymap]),
  look,
];
</script>

<script lang="ts">
/**
 * A script's text in CodeMirror (mdlsvensson, 2026-10-31): the map's language in colour, line numbers, Tab to indent and its
 * own undo. What is typed is sent as in any box: when it is left, or when a save asks. A read-only script can still be
 * selected and copied.
 */
import { untrack } from "svelte";
import type { MapLanguage } from "../bridge/index.ts";
import { t, typedText } from "../controls/index.ts";
import { languages, scriptHighlight } from "./scriptLanguages.ts";

type Props = {
  value: string;
  language: MapLanguage;
  readOnly: boolean;
  /** Its height and the size of its text. */
  class: string;
  onsend: (text: string) => void;
};

let { value, language, readOnly, class: size, onsend }: Props = $props();

// The editor is made anew only when one of these is another, and not for each edit of the triggers.
const reads = $derived(languages[language]);
const locked = $derived(readOnly);

function editing(parent: HTMLElement): () => void {
  const typed = typedText(
    () => view.state.doc.toString(),
    (text) => onsend(text),
  );
  const extensions = [
    // The browser has one list of what was typed for the whole page, and asks this box to take something back also while the cursor
    // is in another. The history would do it, so this stands before that.
    EditorView.domEventHandlers({
      beforeinput: ({ inputType }, view) => !view.hasFocus && inputType.startsWith("history"),
      blur: typed.send,
    }),
    everyBox,
    reads,
    scriptHighlight,
    EditorState.readOnly.of(locked),
    EditorView.contentAttributes.of({ "aria-label": t("triggers.code"), spellcheck: "false" }),
    EditorView.updateListener.of(({ docChanged }) => docChanged && typed.changed()),
  ];
  const stateOf = (doc: string) => EditorState.create({ doc, extensions });
  const view = new EditorView({ parent, state: stateOf(untrack(() => value)) });
  // The map's text, after an edit elsewhere or an undo. The box's own undo starts anew with it: its steps are from another text.
  $effect(() => {
    // Read first, so that this runs for the next one also when the box holds something now.
    const text = value;
    const { state } = view;
    if (typed.holds() || state.toText(text).eq(state.doc)) return;
    view.setState(stateOf(text));
  });
  return () => {
    typed.send();
    view.destroy();
  };
}
</script>

<div
  class="overflow-hidden rounded-[5px] border border-line focus-within:border-accent {size} {readOnly ? 'opacity-60' : ''}"
  data-leaves-keys
  {@attach editing}
></div>
