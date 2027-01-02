// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync, unmount } from "svelte";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { connect, part } from "./bridge/index.ts";
import {
  answered,
  editACampaign,
  editAUnit,
  FakeCore,
  joinTerrain,
  makeAnObject,
  setUpAMap,
  start,
} from "./bridge/testing.ts";
import { console } from "./console/index.ts";
import { sendTyped, view } from "./controls/index.ts";
import { startEditor, subjects } from "./editor.ts";
import schema from "./settings/schemas/hotkeys.schema.json";
import { useFolder } from "./settings/testing.ts";
import { EditorShell } from "./shell/index.ts";
import { aSubject, showWindow } from "./shell/testing.ts";
import CommentBox from "./triggers/CommentBox.svelte";

const map = "C:\\Maps\\Sample";
let core: FakeCore;
let app: Record<string, unknown> | undefined;

/** Starts the editor on a core. */
async function startOn(started: FakeCore): Promise<void> {
  core = started;
  useFolder();
  app = await startEditor(core, document.body);
  flushSync();
}

afterEach(() => {
  if (app) void unmount(app);
  app = undefined;
  cleanup();
  expect(core.unanswered).toEqual([]);
});

/** Starts the editor on a core, and opens what is at a path. */
async function openAt(path: string, conversation: FakeCore): Promise<void> {
  await startOn(conversation);
  // What the editor opens with until the settings turn it off.
  const notice = await screen.findByRole("dialog", { name: /beta software/ });
  await fireEvent.click(within(notice).getByRole("button", { name: "Close" }));
  await waitFor(() => expect(button("Open Folder…").disabled).toBe(false));
  await fireEvent.click(button("Open Folder…"));
  const box = await screen.findByLabelText("Map folder, archive or campaign (.w3x, .w3m, .w3n)");
  await fireEvent.input(box, { target: { value: path } });
  await fireEvent.click(button("Open"));
}

async function openTheMap(conversation = editAUnit()): Promise<void> {
  await openAt(map, conversation);
  // It opens on its terrain.
  await screen.findByText("The map has no terrain file (war3map.w3e), so its ground is not drawn.");
  await fireEvent.click(button("Object Editor"));
  await screen.findByRole("tree");
}

/** Opens the tree's folders one by one, and picks the Footman. */
async function pickTheFootman(): Promise<void> {
  const tree = screen.getByRole("tree");
  await fireEvent.click(await within(tree).findByRole("button", { name: /^Human/ }));
  await fireEvent.click(within(tree).getByRole("button", { name: /^Melee/ }));
  await fireEvent.click(within(tree).getAllByRole("button", { name: /^Units/ })[0] as Element);
  await fireEvent.click(within(tree).getByRole("treeitem", { name: /hfoo$/ }));
  await screen.findByRole("heading", { level: 1, name: /hfoo/ });
}

const button = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const status = () => screen.getByRole("status").textContent?.trim();
const life = () => screen.getByRole("textbox", { name: /^Hit Points Maximum/ }) as HTMLInputElement;
const press = (key: string, target: EventTarget = document.body, more: KeyboardEventInit = {}) =>
  fireEvent.keyDown(target as Element, { key, ...more });
const ctrl = (key: string, target?: EventTarget) => press(key, target, { ctrlKey: true });

describe("the editor", () => {
  it("starts with the user's settings, hotkeys, theme and recent maps", async () => {
    await startOn(start());
    const { style, dataset } = document.documentElement;
    expect([dataset.scheme, style.getPropertyValue("--background-base")]).toEqual([
      "light",
      "#f0f0f0",
    ]);
    expect(screen.queryByRole("dialog")).toBeNull();
    const recent = await screen.findByRole("list", { name: "Recent maps" });
    expect(within(recent).getByRole("button", { name: "Sample" }).title).toBe(map);
    expect(within(recent).getByRole("button", { name: "Gone.w3x" }).title).toBe(
      "C:\\Maps\\Gone.w3x is not there any more.",
    );
    await waitFor(() => expect(button("Open Folder…").disabled).toBe(false));
    expect(button("Open Folder…").textContent).toContain("Ctrl O");
    expect(core.names[0]).toBe("settings.files");
    await fireEvent.click(button("View"));
    await screen.findByRole("menuitem", { name: "Toggle Terminal Ctrl `" });
  });

  it("opens a map, changes a unit, undoes, redoes and saves", async () => {
    await openTheMap();
    expect(document.title).toBe(`${map} — Moonwell Editor`);
    expect(screen.getByTitle("No unsaved changes")).toBeTruthy();

    await pickTheFootman();
    const before = life().value;

    // A value the core refuses stays, with the reason.
    await fireEvent.input(life(), { target: { value: "lots" } });
    await press("Enter", life());
    expect((await screen.findByRole("alert")).textContent).toContain('not "lots"');
    expect(life().value).toBe("lots");
    await press("Escape", life());
    expect(life().value).toBe(before);
    expect(screen.queryByRole("alert")).toBeNull();

    await fireEvent.input(life(), { target: { value: "500" } });
    await press("Enter", life());
    await screen.findByTitle("Objects");
    await waitFor(() =>
      expect(core.names.filter((each) => each === "objects.object").length).toBe(2),
    );
    expect(life().value).toBe("500");

    // Another map waits for what happens to the edit.
    await fireEvent.click(button("File"));
    await fireEvent.click(
      await screen.findByRole("menuitem", { name: "Open Folder… Ctrl Shift O" }),
    );
    const box = await screen.findByLabelText("Map folder, archive or campaign (.w3x, .w3m, .w3n)");
    await fireEvent.input(box, { target: { value: map } });
    await fireEvent.click(button("Open"));
    await screen.findByText("The map has unsaved changes. Save them before opening another map?");
    await fireEvent.click(button("Cancel"));
    expect(life().value).toBe("500");

    // In a box the keys are the box's own while something is typed there.
    await fireEvent.input(life(), { target: { value: "5000" } });
    await ctrl("z", life());
    expect(core.names).not.toContain("map.undo");
    await press("Escape", life());
    await ctrl("z", life());
    await waitFor(() => expect(life().value).toBe(before));
    expect(status()).toBe("Undone");
    await ctrl("z");
    await waitFor(() => expect(status()).toBe("Nothing to undo"));
    await ctrl("y");
    await waitFor(() => expect(life().value).toBe("500"));

    await ctrl("s");
    await waitFor(() => expect(status()).toBe("Saved 1 file"));
    expect(screen.getByTitle("No unsaved changes")).toBeTruthy();
  });

  it("gives a campaign a map and a button, and saves it", async () => {
    await openAt("C:\\Maps\\Saga.w3n", editACampaign());
    await screen.findByText("Add the campaign's maps, then a button for each.");

    await fireEvent.click(button("Add maps"));
    const dialog = within(await screen.findByRole("dialog", { name: "Add map" }));
    await fireEvent.input(dialog.getByRole("textbox"), { target: { value: "C:\\Maps\\One.w3x" } });
    await fireEvent.click(dialog.getByRole("button", { name: "Add" }));
    await fireEvent.click(await screen.findByRole("option", { name: "One.w3x No button" }));
    await fireEvent.click(button("Add button"));
    await screen.findByRole("option", { name: "Untitled Button" });

    const inspector = within(screen.getByRole("complementary", { name: "Inspector" }));
    const title = await inspector.findByRole("textbox", { name: "Title" });
    await fireEvent.input(title, { target: { value: "The Pass" } });
    sendTyped();
    await screen.findByRole("option", { name: "The Pass" });
    await fireEvent.click(inspector.getByRole("button", { name: "Cinematic" }));
    await waitFor(() =>
      expect(inspector.getByRole("button", { name: "Cinematic" }).ariaPressed).toBe("true"),
    );
    await ctrl("s");
    await waitFor(() => expect(status()).toBe("Saved 3 files"));
  });

  it("gives a map another name, and its first player another race", async () => {
    await openAt(map, setUpAMap());
    await waitFor(() => expect(button("Object Editor").disabled).toBe(false));
    await fireEvent.click(button("File"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: /^Map Settings/ }));
    const name = await screen.findByRole("textbox", { name: "Name" });
    await fireEvent.input(name, { target: { value: "The Pass" } });
    sendTyped();
    await waitFor(() => expect(core.names).toContain("mapSettings.set"));

    const sections = within(screen.getByRole("listbox", { name: "Map Settings" }));
    await fireEvent.click(sections.getByRole("option", { name: "Players" }));
    const controller = await screen.findByRole("combobox", { name: "Controller of player 1" });
    expect(controller.textContent).toContain("None");
    controller.focus();
    await press("Enter", controller);
    await fireEvent.pointerUp(await screen.findByRole("option", { name: "User", hidden: true }));
    await waitFor(() => expect(controller.textContent).toContain("User"));
  });

  it("asks for the terrain of a map to be joined to the open one", async () => {
    await openAt(map, joinTerrain());
    await waitFor(() => expect(button("Object Editor").disabled).toBe(false));
    await fireEvent.click(button("Tools"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: /^Join Terrain/ }));
    const dialog = within(await screen.findByRole("dialog", { name: "Create composite map" }));
    await dialog.findByRole("button", { name: "Sample open" });
    await fireEvent.click(dialog.getByRole("button", { name: "Add Maps…" }));
    const box = await dialog.findByRole("textbox", { name: "Full path of a map" });
    await fireEvent.input(box, { target: { value: "C:\\Maps\\One.w3x" } });
    await press("Enter", box);
    const join = dialog.getByRole<HTMLButtonElement>("button", { name: "Join" });
    await dialog.findByRole("button", { name: "One.w3x" });
    await waitFor(() => expect(join.disabled).toBe(false));
    await fireEvent.click(join);
    // The small export that the conversations are recorded with has no tiles.
    expect((await dialog.findByRole("alert")).textContent).toBe(
      "The game has no tile or cliff type Ldrt.",
    );
    expect(core.names).toContain("terrain.composite");
  });

  it("makes a hero from the Paladin, and deletes it", async () => {
    await openTheMap(makeAnObject());
    await fireEvent.input(screen.getByLabelText("Filter objects"), { target: { value: "hpal" } });
    await fireEvent.click(await screen.findByRole("treeitem", { name: /Hpal$/ }));
    await screen.findByRole("heading", { level: 1, name: /Hpal/ });

    await fireEvent.contextMenu(screen.getByRole("treeitem", { name: /Hpal$/ }), { button: 2 });
    const copy = await screen.findByRole("menuitem", { name: /^Copy Ctrl C$/ });
    await press("Escape", copy);
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());

    await press("N", document.body, { ctrlKey: true, shiftKey: true });
    const dialog = within(await screen.findByRole("dialog", { name: /^New Paladin/ }));
    const id = dialog.getByLabelText("Id") as HTMLInputElement;
    expect(id.value).toBe("H000");
    await fireEvent.input(id, { target: { value: "hfoo" } });
    expect(dialog.getByRole("alert").textContent).toBe("hfoo is taken by Changed Name.");
    await press("Enter", id);
    expect(core.names).not.toContain("objects.create");
    await fireEvent.input(id, { target: { value: "H00X" } });
    await press("Enter", id);
    await screen.findByRole("heading", { level: 1, name: /H00X/ });
    expect(status()).toBe("Made H00X, based on Paladin");
    expect(screen.getByTitle("Objects")).toBeTruthy();

    await press("Delete");
    await fireEvent.click(
      within(await screen.findByRole("dialog", { name: /^Delete Paladin/ })).getByRole("button", {
        name: "Delete",
      }),
    );
    await screen.findByRole("heading", { level: 1, name: /Hpal/ });
    await waitFor(() => expect(status()).toBe("Deleted Paladin (H00X) · Ctrl Z brings it back"));
  });

  it("sends what is typed before the page goes", async () => {
    await openTheMap();
    await pickTheFootman();
    await fireEvent.input(life(), { target: { value: "500" } });

    window.dispatchEvent(new Event("beforeunload"));

    await screen.findByTitle("Objects");
  });

  it("says when the core is gone", async () => {
    await openTheMap();
    core.lose();
    await screen.findByText(/^The connection to the editor's core is lost/);
    await ctrl("z");
    await waitFor(() => expect(status()).toMatch(/^The connection to the editor's core is lost/));
  });
});

describe("the commands", () => {
  beforeEach(() => {
    // Nothing is asked for them but whether the game runs.
    core = new FakeCore(() => answered({ running: false }));
    connect(core);
  });
  const shell = () => {
    useFolder();
    return new EditorShell(subjects, console);
  };

  it("have the keys that the schema and the page on the settings say", () => {
    const properties: Record<string, { description: string; default?: unknown }> =
      schema.properties;
    const page = readFileSync("docs/settings.md", "utf8");
    for (const { id, keys } of shell().everyCommand) {
      expect(properties[id]?.default, id).toEqual(keys);
      const row = page.split("\n").find((line) => line.startsWith(`| \`${id}\``)) ?? "";
      const shown = keys.map((key) => (key.includes("`") ? `\`\` ${key} \`\`` : `\`${key}\``));
      expect(row.split("|").at(-2)?.trim(), id).toBe(shown.join(", ") || "none");
    }
  });

  it("are those that the page on the settings has, in the order in which the first of two with one key runs", () => {
    const page = readFileSync("docs/settings.md", "utf8");
    const table = page.slice(page.indexOf("### The commands"));
    const named = [...table.matchAll(/^\| `(\w+)` /gm)].map(([, id]) => id);
    const ids = shell().everyCommand.map(({ id }) => id);
    expect([...named].sort()).toEqual([...new Set(ids)].sort());
    const inSchema = Object.keys(schema.properties).filter((id) => named.includes(id));
    expect(named).toEqual(inSchema);
    // Of the others the schema says that they do nothing.
    for (const [id, { description }] of Object.entries(schema.properties)) {
      const gone = id !== "$schema" && !named.includes(id);
      expect(description.startsWith("No command has it any more."), id).toBe(gone);
    }
  });

  it("are each in a menu, but for those that only set the tool in hand, go to one part of something, or have a button of their own", () => {
    const others = shell()
      .everyCommand.filter(({ menu }) => menu === undefined)
      .map(({ id }) => id);
    expect(others).toEqual([
      ...["selectThings", "moveThings", "rotateThings", "scaleThings", "selectArea"],
      ...["terrainTools", "groundTools", "cliffTools", "waterTools", "placeThings"],
      ...["regionTools", "cameraTools", "lightTools", "brushSmaller", "brushLarger"],
      ...["brushWeaker", "brushStronger"],
      ...["mapDescription", "mapOptions", "mapWater", "loadingScreen", "mapPreferences"],
      ...["postProcessing", "mapPlayers", "mapForces", "startPriorities", "mapTechtree"],
      ...[
        "mapAbilities",
        "mapUpgrades",
        "mapConstants",
        "mapInterface",
        "campaignDescription",
        "campaignScreen",
        "mapBounds",
        "mapTileset",
      ],
      ...["itemTables", "randomGroups"],
      ...["play", "stopGame", "newItem", "compositeMap"],
    ]);
  });

  it("have no key twice where only one of them can run", () => {
    const all = shell();
    expect(all.everyCommand.filter((command) => all.rivalOf(command)).map(({ id }) => id)).toEqual(
      [],
    );
  });
});

describe("a page with something typed", () => {
  const { remove } = Element.prototype;
  // Chromium sends the box that has the focus these events as it takes it away. jsdom sends none.
  beforeEach(() => {
    Element.prototype.remove = function (this: Element) {
      const { activeElement } = document;
      if (activeElement && this.contains(activeElement)) {
        for (const name of ["change", "blur"]) activeElement.dispatchEvent(new Event(name));
      }
      remove.call(this);
    };
  });
  afterEach(() => {
    Element.prototype.remove = remove;
  });

  /** A window with a comment typed on the page that shows, and another page on F6. */
  async function typeAComment() {
    const [triggers, objects] = [aSubject("showTriggers", "A"), aSubject("showObjects", "B")];
    const onsend = (comment: string) => void part("triggers").setHeader({ comment });
    triggers.page.stage = view(CommentBox, { value: "", disabled: false, class: "", onsend });
    objects.page.keys = ["F6"];
    const answers = { "triggers.setHeader": () => answered() };
    const shown = await showWindow(answers, undefined, [triggers, objects]);
    core = shown.core;
    await shown.shell.session.open("A");
    flushSync();
    const box = screen.getByRole("textbox", { name: "Comment" });
    box.focus();
    await fireEvent.input(box, { target: { value: "Typed" } });
    return { ...shown, triggers, objects };
  }

  it("sends it before a key shows another", async () => {
    const { shell, asked } = await typeAComment();
    await press("F6", document.activeElement ?? undefined);
    flushSync();
    expect(shell.page?.name).toBe("B");
    expect(asked("triggers.setHeader")).toEqual([{ comment: "Typed" }]);
  });

  it("sends it as Svelte takes the box away, when nothing did before", async () => {
    const { shell, triggers, objects, asked } = await typeAComment();
    // What the box was given is there still, as for one that goes from a page that stays.
    objects.page.stage.props = triggers.page.stage.props;
    shell.goTo(objects);
    flushSync();
    expect(asked("triggers.setHeader")).toEqual([{ comment: "Typed" }]);
  });
});
