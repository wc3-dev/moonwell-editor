// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { afterEach, describe, expect, it, vi } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { OpenMap, Shell } from "../controls/index.ts";
import { allThemes, legible, settings, standsIn, themeWith } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { console } from "./index.ts";
import type { openScreen, Screen, Size } from "./xterm.ts";

/** A screen in place of xterm.js's: a box that has the cursor when the screen has it, and the test types and resizes. */
type FakeScreen = Screen & {
  readonly box: HTMLTextAreaElement;
  written: string;
  /** The build of Windows it was told of, and what was written by then. */
  runs: [number, string] | null;
  colors: Parameters<Screen["wear"]>[0];
  gone: boolean;
  type(text: string): void;
  resize(size: Size): void;
};

const fake = vi.hoisted(() => ({ screens: [] as FakeScreen[], opens: null as Error | null }));

vi.mock("./xterm.ts", () => ({
  openScreen: (async (element, { ontype, onresize }) => {
    if (fake.opens) throw fake.opens;
    const box = element.appendChild(document.createElement("textarea"));
    const made: FakeScreen = {
      box,
      size: { columns: 100, rows: 24 },
      written: "",
      runs: null,
      colors: {},
      gone: false,
      fit: () => {},
      runsOn: (build) => {
        made.runs = [build, made.written];
      },
      write: (text) => {
        made.written += text;
      },
      focus: () => box.focus(),
      get focused() {
        return document.activeElement === box;
      },
      wear: (colors) => {
        made.colors = colors;
      },
      dispose: () => {
        made.gone = true;
      },
      type: ontype,
      resize: (size) => {
        Object.assign(made, { size });
        onresize(size);
      },
    };
    fake.screens.push(made);
    return made;
  }) satisfies typeof openScreen,
}));

const shells = [
  { id: "pwsh", name: "PowerShell 7" },
  { id: "bash", name: "Git Bash" },
];

afterEach(() => {
  cleanup();
  fake.screens.length = 0;
  fake.opens = null;
});

type Answers = Record<string, (args: never) => ReturnType<typeof answered>>;

/** The panel under a page, over a core that answers what the test says. */
function show(answers: Answers = {}, folder: Parameters<typeof useFolder>[0] = {}) {
  let lastId = 0;
  const all: Answers = {
    closeAll: () => answered(),
    shells: () => answered(shells),
    start: ({ shell }: { shell: string }) => {
      const { id, name } = shells.find((each) => each.id === shell) ??
        shells[0] ?? { id: "", name: "" };
      return answered({ id: ++lastId, shell: id, name, windowsBuild: 19045 });
    },
    ...answers,
  };
  const core = new FakeCore(({ command, args }) =>
    all[command.split(".")[1] ?? ""]?.(args as never),
  );
  connect(core);
  useFolder(folder);
  const map = new SvelteMap<"open", OpenMap>();
  const said: string[] = [];
  const wrong = new SvelteMap<"problems" | "warnings", string[]>();
  const shell = {
    get map() {
      return map.get("open") ?? null;
    },
    get problems() {
      return wrong.get("problems") ?? [];
    },
    get warnings() {
      return wrong.get("warnings") ?? [];
    },
    say: (text: string) => void said.push(text),
  } as unknown as Shell;
  const made = console(shell);
  const { commands, view, setting } = made;
  const run = (id: string) => {
    commands.find((command) => command.id === id)?.run();
    flushSync();
  };
  render(view.component, view.props);
  /** What the core was asked or told by a message of the terminal's, in order. */
  const sent = (message: string) =>
    core.asked.filter(({ command }) => command === `terminal.${message}`).map(({ args }) => args);
  const tell = (event: string, payload: object) => {
    core.tell({ event: `terminal.${event}`, payload });
    flushSync();
  };
  /** Opens a map, or reads the one that is open again. */
  const openMap = (path: string) => {
    const state = { dirty: false } as OpenMap["state"];
    map.set("open", { id: idOf(path), info: mapAt(path), state });
    flushSync();
  };
  const toggle = () => run("terminal");
  const toggleConsole = () => run("console");
  return { core, console: made, said, setting, sent, tell, openMap, toggle, toggleConsole, wrong };
}

const panel = () => screen.getByRole("region", { name: "Console" });
const shows = () => !panel().classList.contains("hidden");
/** The tabs of the shells, which come after the problems'. */
const tabs = () => screen.queryAllByRole("tab").slice(1);
const problems = () => screen.queryAllByRole("tab")[0] as HTMLElement;
const names = () => tabs().map((tab) => tab.textContent?.trim());
const chosen = () => tabs().findIndex((tab) => tab.getAttribute("aria-selected") === "true");
const click = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
const cursor = () => fake.screens.findIndex((each) => each.focused);

/** The panel with a number of shells that run. */
async function open(count = 1, ...how: Parameters<typeof show>) {
  const shown = show(...how);
  shown.toggle();
  for (let at = 1; at < count; at++) await click("New terminal");
  await waitFor(() => expect(names()).toEqual(Array(count).fill("PowerShell 7")));
  return shown;
}

describe("the terminal", () => {
  it("opens with a shell of its size and the cursor in it", async () => {
    const { sent, toggle } = show();
    expect(shows()).toBe(false);
    toggle();
    expect(shows()).toBe(true);
    await waitFor(() => expect(cursor()).toBe(0));
    expect(sent("start")).toEqual([{ shell: "", columns: 100, rows: 24 }]);
    await waitFor(() => expect(names()).toEqual(["PowerShell 7"]));
  });

  it("hides while its shell runs on, and finds it again", async () => {
    const { sent, toggle } = await open();
    toggle();
    expect(shows()).toBe(false);
    (document.activeElement as HTMLElement).blur();
    toggle();
    expect(shows()).toBe(true);
    await waitFor(() => expect(cursor()).toBe(0));
    expect([sent("start").length, sent("close").length, fake.screens[0]?.gone]).toEqual([
      1,
      0,
      false,
    ]);

    await click("Hide Console");
    expect(shows()).toBe(false);
  });

  it("starts without the shells of the page before", () => {
    expect(show().sent("closeAll")).toEqual([{}]);
  });

  it("leaves the shell every key but the palette's, its own and those to the pages", async () => {
    await open();
    const taking = fake.screens[0]?.box.closest("[data-leaves-keys]");
    expect(taking?.getAttribute("data-leaves-keys")?.split(" ")).toEqual([
      ...["commandPalette", "terminal", "nextPage", "previousPage", "pages"],
    ]);
  });

  it("wears the theme", async () => {
    await open(1, {}, { settings: '{"appearance.theme": "nord"}' });
    const colors = (id: string) => {
      const all = themeWith(id)?.colors;
      return {
        background: all?.["terminal.background"],
        selectionBackground: all?.["terminal.selection"],
        brightRed: all?.["terminal.brightRed"],
      };
    };
    expect(fake.screens[0]?.colors).toMatchObject(colors("nord"));
    settings.theme = "dracula";
    flushSync();
    expect(fake.screens[0]?.colors).toMatchObject(colors("dracula"));
    expect(Object.keys(fake.screens[0]?.colors ?? {})).toHaveLength(21);
  });

  it("writes the letter under the cursor so that it reads, in every theme", async () => {
    await open(1);
    for (const { id, colors } of allThemes()) {
      settings.theme = id;
      flushSync();
      const { cursor = "", cursorAccent = "" } = fake.screens[0]?.colors ?? {};
      expect(cursor, id).toBe(colors["terminal.cursor"]);
      expect(legible(cursorAccent, cursor), id).toBe(cursorAccent);
    }
    // The terminal's own background, where that reads.
    settings.theme = "light-plus";
    flushSync();
    expect(fake.screens[0]?.colors.cursorAccent).toBe("#ffffff");
  });
});

describe("a shell", () => {
  it("prints on its own screen, also what it printed before the page knew it", async () => {
    const { tell, toggle } = show();
    toggle();
    tell("output", { id: 1, text: "ear" });
    tell("output", { id: 1, text: "ly " });
    await waitFor(() => expect(fake.screens[0]?.written).toBe("early "));
    await click("New terminal");
    await waitFor(() => expect(names()).toHaveLength(2));
    await waitFor(() => expect(names()[1]).toBe("PowerShell 7"));
    tell("output", { id: 2, text: "two" });
    tell("output", { id: 1, text: "one" });
    expect(fake.screens.map((each) => each.written)).toEqual(["early one", "two"]);
  });

  it("has its screen told of the build of Windows before anything is written", async () => {
    const { tell, toggle } = show();
    toggle();
    tell("output", { id: 1, text: "early" });
    await waitFor(() => expect(fake.screens[0]?.written).toBe("early"));
    expect(fake.screens[0]?.runs).toEqual([19045, ""]);
  });

  it("gets what is typed in order, also what was typed before it had started", async () => {
    const { sent, toggle } = show();
    toggle();
    await waitFor(() => expect(fake.screens).toHaveLength(1));
    fake.screens[0]?.type("d");
    fake.screens[0]?.type("i");
    await waitFor(() => expect(names()).toEqual(["PowerShell 7"]));
    fake.screens[0]?.type("r");
    expect(sent("write")).toEqual([
      { id: 1, text: "di" },
      { id: 1, text: "r" },
    ]);
  });

  it("is told of another size, also when that came while it started", async () => {
    const { sent, toggle } = show();
    toggle();
    await waitFor(() => expect(sent("start")).toHaveLength(1));
    fake.screens[0]?.resize({ columns: 90, rows: 24 });
    await waitFor(() => expect(sent("resize")).toEqual([{ id: 1, columns: 90, rows: 24 }]));
    fake.screens[0]?.resize({ columns: 80, rows: 20 });
    expect(sent("resize").at(-1)).toEqual({ id: 1, columns: 80, rows: 20 });
  });

  it("that ends takes its tab, and the cursor goes on only from there", async () => {
    const { tell } = await open(3);
    await waitFor(() => expect(cursor()).toBe(2));
    tell("exit", { id: 3, code: 0 });
    expect([tabs().length, chosen(), fake.screens[2]?.gone]).toEqual([2, 1, true]);
    await waitFor(() => expect(cursor()).toBe(1));

    const elsewhere = document.body.appendChild(document.createElement("input"));
    elsewhere.focus();
    tell("exit", { id: 2, code: 0 });
    expect([tabs().length, chosen()]).toEqual([1, 0]);
    tell("exit", { id: 1, code: 0 });
    expect(shows()).toBe(false);
    await Promise.resolve();
    expect(document.activeElement).toBe(elsewhere);
    elsewhere.remove();
  });

  it("that ends before the page knew it leaves no tab", async () => {
    const { sent, toggle } = show({
      start: () =>
        answered(
          { id: 7, shell: "pwsh", name: "PowerShell 7", windowsBuild: 22631 },
          { event: "terminal.output", payload: { id: 7, text: "no such folder" } },
          { event: "terminal.exit", payload: { id: 7, code: 1 } },
        ),
    });
    toggle();
    expect(tabs()).toHaveLength(1);
    await waitFor(() => expect(tabs()).toHaveLength(0));
    expect(sent("close")).toEqual([]);
  });

  it("that does not start leaves no tab and says why", async () => {
    const { said, toggle } = show({ start: () => refused("noShell", "No shell was found.") });
    toggle();
    await waitFor(() => expect(said).toEqual(["The terminal did not start: No shell was found."]));
    flushSync();
    expect(shows()).toBe(false);
  });

  it("does not start without a screen, and says so too", async () => {
    fake.opens = new Error("The file is gone.");
    const { said, sent, toggle } = show();
    toggle();
    await waitFor(() => expect(said).toEqual(["The terminal did not start: The file is gone."]));
    expect(sent("start")).toEqual([]);
  });
});

describe("the tabs", () => {
  it("show the shell that is clicked, with the cursor in it, or that the arrow keys go to", async () => {
    await open(2);
    expect(chosen()).toBe(1);
    await fireEvent.click(tabs()[0] as Element);
    expect(chosen()).toBe(0);
    await waitFor(() => expect(cursor()).toBe(0));

    tabs()[0]?.focus();
    await fireEvent.keyDown(tabs()[0] as Element, { key: "ArrowRight" });
    await waitFor(() => expect(chosen()).toBe(1));
    expect(document.activeElement).toBe(tabs()[1]);
    await fireEvent.keyDown(tabs()[1] as Element, { key: "Enter" });
    await waitFor(() => expect(cursor()).toBe(1));
  });

  it("leave the arrows with Alt to the page", async () => {
    await open(2);
    tabs()[1]?.focus();
    const heard = vi.fn();
    document.body.addEventListener("keydown", heard, { once: true });
    const key = { key: "ArrowLeft", altKey: true };
    expect(await fireEvent.keyDown(tabs()[1] as Element, key)).toBe(true);
    expect(heard).toHaveBeenCalledOnce();
    expect(chosen()).toBe(1);
  });

  it("show again as they were left, also when an arrow key went to one", async () => {
    const { toggle, toggleConsole } = await open(2);
    tabs()[1]?.focus();
    await fireEvent.keyDown(tabs()[1] as Element, { key: "ArrowLeft" });
    await waitFor(() => expect(chosen()).toBe(0));
    toggleConsole();
    toggleConsole();
    expect(chosen()).toBe(0);
    toggle();
    toggle();
    expect([shows(), chosen()]).toEqual([true, 0]);
  });

  it("of what there is only one of each keep their names whole when there are many shells", async () => {
    await open(2);
    expect(problems().classList.contains("shrink-0")).toBe(true);
    for (const tab of tabs()) expect(tab.classList.contains("min-w-0")).toBe(true);
  });

  it("start any shell of the computer from the list beside them", async () => {
    const { sent } = await open();
    await click("Choose shell");
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Git Bash" }));
    await waitFor(() => expect(names()).toEqual(["PowerShell 7", "Git Bash"]));
    expect(sent("start").at(-1)).toMatchObject({ shell: "bash" });
    await waitFor(() => expect(cursor()).toBe(1));
  });

  it("have no list where the core cannot say, which is said, nor once the console is hidden", async () => {
    let answer = () => refused("failed", "No shells.");
    const { said, toggleConsole } = await open(1, { shells: () => answer() });
    await click("Choose shell");
    await waitFor(() => expect(said).toEqual(["No shells."]));
    answer = () => answered(shells) as never;
    const pick = click("Choose shell");
    toggleConsole();
    expect(shows()).toBe(false);
    await pick;
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(screen.queryByRole("menuitem")).toBeNull();
  });

  it("each close with their button or Delete, and the one beside shows", async () => {
    const { sent, toggle } = await open(3);
    await fireEvent.click(screen.getAllByTitle("Close PowerShell 7")[2] as Element);
    expect(sent("close")).toEqual([{ id: 3 }]);
    expect([tabs().length, chosen(), fake.screens[2]?.gone]).toEqual([2, 1, true]);
    await waitFor(() => expect(cursor()).toBe(1));

    // Another than the one that shows.
    await fireEvent.click(screen.getAllByTitle("Close PowerShell 7")[0] as Element);
    expect([tabs().length, chosen(), sent("close").at(-1)]).toEqual([1, 0, { id: 1 }]);

    // The page under it does not hear the key.
    expect(await fireEvent.keyDown(tabs()[0] as Element, { key: "Delete" })).toBe(false);
    expect(shows()).toBe(false);
    toggle();
    await waitFor(() => expect(sent("start")).toHaveLength(4));
    expect(shows()).toBe(true);
  });

  it("closed while its shell starts ends it once it has", async () => {
    const start = () => {
      screen.getByTitle("Close Terminal").click();
      return answered({ id: 7, shell: "pwsh", name: "PowerShell 7", windowsBuild: 22631 });
    };
    const { sent, toggle } = show({ start });
    toggle();
    await waitFor(() => expect(sent("close")).toEqual([{ id: 7 }]));
    expect(shows()).toBe(false);
  });

  it("closed before its screen is there starts no shell", async () => {
    const { sent, toggle } = show();
    toggle();
    await fireEvent.click(screen.getByTitle("Close Terminal"));
    await waitFor(() => expect(fake.screens[0]?.gone).toBe(true));
    expect([sent("start"), sent("close")]).toEqual([[], []]);
  });
});

describe("the shell of the settings", () => {
  const folder = { settings: '{"terminal.shell": "bash"}' };

  it("runs in each new terminal", async () => {
    const { sent, toggle } = show({}, folder);
    toggle();
    await waitFor(() => expect(names()).toEqual(["Git Bash"]));
    await click("New terminal");
    await waitFor(() => expect(names()).toEqual(["Git Bash", "Git Bash"]));
    expect(sent("start")).toMatchObject([{ shell: "bash" }, { shell: "bash" }]);
  });

  it("is chosen there from those of the computer, the first one until then", async () => {
    const { setting } = show();
    render(setting.component, setting.props);
    const box = await screen.findByRole("combobox", { name: "Terminal" });
    expect(box.textContent?.trim()).toBe("PowerShell 7");
    await fireEvent.keyDown(box, { key: "Enter" });
    await fireEvent.pointerUp(await screen.findByRole("option", { name: "Git Bash" }));
    await waitFor(() => expect(box.textContent?.trim()).toBe("Git Bash"));
    expect(settings.terminalShell).toBe("bash");
  });

  it("that is not on the computer any more shows the one that runs, which can be picked", async () => {
    const { setting } = show({}, { settings: '{"terminal.shell": "zsh"}' });
    render(setting.component, setting.props);
    const box = await screen.findByRole("combobox", { name: "Terminal" });
    expect(box.textContent?.trim()).toBe("PowerShell 7");
    await fireEvent.keyDown(box, { key: "Enter" });
    await fireEvent.pointerUp(await screen.findByRole("option", { name: "PowerShell 7" }));
    expect(settings.terminalShell).toBe("pwsh");
  });

  it("can be the one that runs in place of a value that is none", async () => {
    const { setting } = show({}, { settings: '{"terminal.shell": 5}' });
    render(setting.component, setting.props);
    const box = await screen.findByRole("combobox", { name: "Terminal" });
    expect([box.textContent?.trim(), standsIn("terminalShell")]).toEqual(["PowerShell 7", true]);
    await fireEvent.keyDown(box, { key: "Enter" });
    await fireEvent.pointerUp(await screen.findByRole("option", { name: "PowerShell 7" }));
    expect([settings.terminalShell, standsIn("terminalShell")]).toEqual(["pwsh", false]);
  });

  it("is not asked for on a computer without any", async () => {
    const { core, setting } = show({ shells: () => answered([]) });
    render(setting.component, setting.props);
    await waitFor(() => expect(core.names).toContain("terminal.shells"));
    flushSync();
    expect(screen.queryByRole("heading", { name: "Terminal" })).toBeNull();
  });
});

describe("another map", () => {
  it("gets a shell of its own where some run, and leaves those alone", async () => {
    const { openMap, sent } = await open();
    openMap("C:\\Maps\\Arena");
    await waitFor(() => expect(names()).toEqual(["PowerShell 7", "PowerShell 7"]));
    expect([chosen(), sent("close").length]).toEqual([1, 0]);
    await waitFor(() => expect(cursor()).toBe(1));

    // The same map, read again.
    openMap("C:\\Maps\\Arena");
    openMap("C:\\Maps\\Other");
    await waitFor(() => expect(sent("start")).toHaveLength(3));
    expect(tabs()).toHaveLength(3);
  });

  it("leaves a hidden console hidden, and gets its shell once that shows", async () => {
    const { openMap, sent, toggle } = await open();
    toggle();
    openMap("C:\\Maps\\Arena");
    openMap("C:\\Maps\\Other");
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect([shows(), tabs().length, sent("start").length]).toEqual([false, 1, 1]);

    toggle();
    await waitFor(() => expect(names()).toEqual(["PowerShell 7", "PowerShell 7"]));
    expect([shows(), chosen()]).toEqual([true, 1]);
    await waitFor(() => expect(cursor()).toBe(1));
    // From then on the console shows as it was.
    toggle();
    toggle();
    expect([shows(), tabs().length]).toEqual([true, 2]);
  });

  it.each([
    ["a click", () => fireEvent.click(tabs()[0] as Element)],
    ["an arrow key", () => fireEvent.keyDown(problems(), { key: "ArrowRight" })],
  ])("gets none once the user goes to an older one with %s", async (_, go) => {
    const { console, openMap, sent, toggle } = await open();
    console.showProblems();
    flushSync();
    openMap("C:\\Maps\\Arena");
    problems().focus();
    await go();
    await waitFor(() => expect(chosen()).toBe(0));
    toggle();
    toggle();
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect([shows(), names().length, sent("start").length]).toEqual([true, 1, 1]);
  });

  it("does not open the console when none runs", () => {
    const { openMap } = show();
    openMap("C:\\Maps\\Arena");
    expect(shows()).toBe(false);
  });
});

describe("the problems", () => {
  const list = () => screen.queryByRole("tabpanel", { name: "Problems" });

  it("have the first tab, with their number and what the last save warned of first", () => {
    const { console, wrong } = show();
    console.showProblems();
    flushSync();
    expect([shows(), problems().textContent?.trim()]).toEqual([true, "Problems"]);
    expect(list()?.textContent).toContain("Nothing is wrong");
    wrong.set("problems", ["A file is odd."]);
    wrong.set("warnings", ["The script is old."]);
    flushSync();
    expect(problems().textContent?.trim()).toBe("Problems (2)");
    expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "The script is old.",
      "A file is odd.",
    ]);
  });

  it("do not open the console by themselves", () => {
    const { wrong } = show();
    wrong.set("problems", ["A file is odd."]);
    flushSync();
    expect(shows()).toBe(false);
  });

  it("give way to the shells with the terminal's key, which hides the console from there", async () => {
    const { console, toggle } = await open(2);
    console.showProblems();
    flushSync();
    expect([shows(), chosen()]).toEqual([true, -1]);
    toggle();
    expect([shows(), chosen()]).toEqual([true, 1]);
    toggle();
    expect(shows()).toBe(false);
  });

  it("show again when the console does, if they showed last", async () => {
    const { console, toggleConsole, sent } = await open();
    console.showProblems();
    flushSync();
    toggleConsole();
    expect(shows()).toBe(false);
    toggleConsole();
    expect([shows(), chosen(), sent("start").length]).toEqual([true, -1, 1]);
  });
});
