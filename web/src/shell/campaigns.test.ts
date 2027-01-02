// @vitest-environment jsdom
/** The window with a campaign beside the map: how the user goes from the one to the other, and what each has. */
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { MapState } from "../bridge/index.ts";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import type { Subject } from "../controls/index.ts";
import { aSubject, changed, command, showWindow, stateOf } from "./testing.ts";

afterEach(cleanup);

const saga = "C:\\Saga.w3n";
const one = `${saga}\\One.w3x`;

/** The page of a map, that of both and that of a campaign, as the editor has them. */
function subjects(): Subject[] {
  const both = aSubject("showObjects", "Object Editor");
  both.everywhere = [
    { ...command("mapOptions"), menu: "tools.1", of: "map" },
    command("mapConstants"),
  ];
  return [
    { ...aSubject("showTerrain", "Terrain Editor", command("raise", "R")), of: "map" },
    both,
    { ...aSubject("showCampaign", "Campaign Editor"), of: "campaign" },
  ];
}

/** A core that has a map and a campaign open beside each other, as the real one does. */
function twoOpen() {
  const open = new Map<boolean, { info: ReturnType<typeof mapAt>; state: MapState }>();
  let version = 0;
  let front = false;
  const now = () => open.get(front);
  return {
    /** Edits the one in front. Gives what the core tells then. */
    edit() {
      const doc = now();
      if (!doc) throw new Error("Nothing is in front.");
      doc.state = stateOf(++version, true);
      return changed(doc.state);
    },
    answers: {
      "map.open": ({ path, discard }: { path: string; discard: boolean }) => {
        const isCampaign = path.endsWith(".w3n");
        if (open.get(isCampaign)?.state.dirty && !discard) return refused("unsaved");
        front = isCampaign;
        const info = mapAt(path, {
          isCampaign,
          campaign: path.startsWith(`${saga}\\`) ? saga : null,
        });
        const state = stateOf(++version);
        open.set(front, { info, state });
        return answered(info, changed(state));
      },
      "map.show": ({ campaign }: { campaign: boolean }) => {
        front = campaign;
        return answered({ readAgain: null, note: "" }, changed(now()?.state ?? stateOf(0)));
      },
      "map.current": () => {
        const doc = now();
        return answered(doc ? { map: doc.info, state: doc.state, beside: null } : null);
      },
      "map.save": () => {
        const doc = now();
        if (!doc) return refused("noMap");
        doc.state = { ...doc.state, dirty: false };
        return answered({ written: ["a"], removed: [], note: "" }, changed(doc.state));
      },
      "map.close": () => {
        open.delete(front);
        return answered();
      },
    },
  };
}

async function show(more = {}) {
  const two = twoOpen();
  const window = await showWindow({ ...two.answers, ...more }, undefined, subjects());
  return { ...window, edit: () => window.core.tell(two.edit()) };
}

const namesIn = (group: string) =>
  within(screen.getByRole("group", { name: group }))
    .getAllByRole("button")
    .map((button) => button.getAttribute("aria-label") ?? button.textContent?.trim());
const inSwitch = (name: string) =>
  within(screen.getByRole("group", { name: "Editors" })).getByRole("button", {
    name,
  }) as HTMLButtonElement;
const pressed = () =>
  within(screen.getByRole("group", { name: "Editors" }))
    .getAllByRole("button", { pressed: true })
    .map((button) => button.getAttribute("aria-label"));

describe("the campaign's button", () => {
  it("is in the top bar whatever is open, and leads to where one is made or opened", async () => {
    const { shell, asked } = await show({ "map.ask": () => answered(null) });
    expect(namesIn("Editors")).toEqual(["Terrain Editor", "Object Editor", "Campaign Editor"]);
    expect(inSwitch("Terrain Editor").disabled).toBe(true);
    await fireEvent.click(inSwitch("Campaign Editor"));
    expect(pressed()).toEqual(["Campaign Editor"]);
    const page = within(await screen.findByRole("region", { name: "Campaign Editor" }));
    expect(page.getByRole("button", { name: "New Campaign…" })).toBeTruthy();
    await fireEvent.click(page.getByRole("button", { name: "Open Campaign…" }));
    expect(asked("map.ask")).toEqual([{ kind: "campaign" }]);
    await waitFor(() => expect(shell.canOpen).toBe(true));

    // And back to where a map is opened.
    await fireEvent.click(inSwitch("Terrain Editor"));
    await screen.findByRole("group", { name: "Start" });
    await shell.session.open("C:\\A.w3x");
    flushSync();
    await fireEvent.click(inSwitch("Campaign Editor"));
    await screen.findByRole("region", { name: "Campaign Editor" });
    expect(shell.map).toBeNull();
    await fireEvent.click(inSwitch("Object Editor"));
    expect(shell.map?.info.path).toBe("C:\\A.w3x");
    expect(pressed()).toEqual(["Object Editor"]);
    // The core has had the map in front all the time.
    expect(asked("map.show")).toEqual([]);
  });

  it("opens the campaign that the map is in, where none is open", async () => {
    const { shell } = await show();
    await shell.session.open(one);
    flushSync();
    await fireEvent.click(inSwitch("Campaign Editor"));
    await waitFor(() => expect(shell.map?.info.path).toBe(saga));
    expect(shell.shows("showCampaign")).toBe(true);
    expect(shell.session.opened("map")?.info.path).toBe(one);
  });
});

describe("a campaign beside a map", () => {
  it("stays open while its maps are edited, each with what is not saved of it", async () => {
    const { shell, asked, edit } = await show();
    await shell.session.open(saga);
    flushSync();
    expect(namesIn("Editors")).toEqual(["Terrain Editor", "Object Editor", "Campaign Editor"]);
    expect(namesIn("Pages of the campaign")).toEqual(["Campaign Editor", "Object Editor"]);
    await shell.openMap(one);
    flushSync();
    expect(pressed()).toEqual(["Terrain Editor"]);
    expect(screen.queryByRole("group", { name: "Pages of the campaign" })).toBeNull();
    const { id } = shell.map ?? {};
    edit();

    await fireEvent.click(inSwitch("Campaign Editor"));
    await waitFor(() => expect(shell.map?.info.path).toBe(saga));
    expect(shell.map?.state.dirty).toBe(false);
    await fireEvent.click(inSwitch("Object Editor"));
    await waitFor(() => expect(shell.map?.info.path).toBe(one));
    expect([shell.map?.id, shell.map?.state.dirty]).toEqual([id, true]);
    expect(asked("map.open")).toHaveLength(2);
    // The map that is open only comes to the front.
    await shell.session.turn("campaign");
    await shell.openMap(one);
    expect(shell.map?.id).toBe(id);
    expect(asked("map.open")).toHaveLength(2);
  });

  it("has its own objects and files, to which back goes as to any page", async () => {
    const { shell } = await show();
    await shell.session.open(one);
    await shell.session.open(saga);
    flushSync();
    const pages = within(screen.getByRole("group", { name: "Pages of the campaign" }));
    await fireEvent.click(pages.getByRole("button", { name: "Object Editor" }));
    expect([shell.opened, shell.shows("showObjects")]).toEqual(["campaign", true]);
    expect(pressed()).toEqual(["Campaign Editor"]);
    shell.showNext(1);
    expect(shell.shows("showCampaign")).toBe(true);

    await fireEvent.click(inSwitch("Object Editor"));
    await waitFor(() => expect(shell.shows("showObjects")).toBe(true));
    expect(shell.opened).toBe("map");
    shell.walk(-1);
    await waitFor(() => expect(shell.history.ahead).toHaveLength(1));
    expect([shell.opened, shell.shows("showCampaign")]).toEqual(["campaign", true]);
    shell.walk(1);
    await waitFor(() => expect(shell.opened).toBe("map"));
    expect(shell.shows("showObjects")).toBe(true);
  });

  it("has none of the map's commands, nor the map any of its own", async () => {
    const { shell } = await show();
    const names = () => shell.menuOf("tools").map((item) => (item === "line" ? item : item.name));
    const canRun = (id: string) => shell.canRun(shell.command(id));
    await shell.session.open(one);
    expect(names()).toEqual(["Does mapOptions", "line", "Join Terrain to This Map…"]);
    expect(screen.getByRole("button", { name: "Tools" })).toBeTruthy();
    expect(shell.commandOf("R")?.id).toBe("raise");
    expect([canRun("closeMap"), canRun("closeCampaign")]).toEqual([true, false]);
    expect(shell.command("save").name).toBe("Save Map");
    await shell.session.open(saga);
    flushSync();
    expect(names()).toEqual([]);
    expect(screen.queryByRole("button", { name: "Tools" })).toBeNull();
    expect(shell.commandOf("R")).toBeUndefined();
    expect([canRun("closeMap"), canRun("closeCampaign")]).toEqual([false, true]);
    expect([canRun("mapOptions"), canRun("mapConstants")]).toEqual([false, true]);
    expect(shell.command("save").name).toBe("Save Campaign");
  });

  it("is saved first when one of its maps opens, or that comes without what is not saved", async () => {
    const { shell, asked, edit } = await show();
    await shell.session.open(saga);
    edit();
    const opening = shell.openMap(one);
    const dialog = async () =>
      within(await screen.findByRole("dialog", { name: "Unsaved changes" }));
    expect((await dialog()).getByText(/^The campaign has unsaved changes\./)).toBeTruthy();
    await fireEvent.click((await dialog()).getByRole("button", { name: "Not Now" }));
    await opening;
    expect(shell.map?.info.path).toBe(one);
    expect(shell.session.opened("campaign")?.state.dirty).toBe(true);

    await shell.session.turn("campaign");
    const other = shell.openMap(`${saga}\\Two.w3x`);
    await fireEvent.click((await dialog()).getByRole("button", { name: "Save" }));
    await other;
    expect(asked("map.save")).toHaveLength(1);
    expect(shell.session.opened("campaign")?.state.dirty).toBe(false);
  });

  it("lets its maps open as they are when it has other buttons alone", async () => {
    const { shell, core } = await show();
    await shell.session.open(saga);
    core.tell(changed({ ...stateOf(7, true), parts: { campaign: { version: 7, changes: 1 } } }));
    await shell.openMap(one);
    expect(shell.map?.info.path).toBe(one);
  });

  it("is asked about too when the window closes, and shows meanwhile", async () => {
    const { shell, edit } = await show();
    await shell.session.open(saga);
    edit();
    await shell.session.open("C:\\A.w3x");
    edit();
    const closing = shell.session.mayClose();
    const discard = async () =>
      fireEvent.click(await screen.findByRole("button", { name: "Discard" }));
    await discard();
    await waitFor(() => expect(shell.opened).toBe("campaign"));
    await discard();
    expect(await closing).toBe(true);
  });

  it("is closed alone, and the map as well", async () => {
    const { shell, asked, edit } = await show();
    await shell.session.open(one);
    await shell.session.open(saga);
    edit();
    const closing = shell.session.close();
    await fireEvent.click(await screen.findByRole("button", { name: "Discard" }));
    await closing;
    flushSync();
    expect(asked("map.close")).toEqual([{ discard: true }]);
    expect([shell.map, shell.opened]).toEqual([null, "campaign"]);
    expect(screen.getByRole("region", { name: "Campaign Editor" })).toBeTruthy();
    await shell.session.turn("map");
    expect(shell.map?.info.path).toBe(one);
    await shell.session.close();
    flushSync();
    expect(screen.getByRole("group", { name: "Start" })).toBeTruthy();
  });

  it("is made without a word of the map's edits, which stay as they are", async () => {
    const { shell, asked, edit } = await show({ "newMap.campaign": () => answered(saga) });
    await shell.session.open("C:\\A.w3x");
    edit();
    flushSync();
    await fireEvent.click(inSwitch("Campaign Editor"));
    await fireEvent.click(await screen.findByRole("button", { name: "New Campaign…" }));
    await waitFor(() => expect(shell.map?.info.path).toBe(saga));
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(asked("map.save")).toEqual([]);
    expect(shell.session.opened("map")?.state.dirty).toBe(true);
  });

  it("is not asked about when the window closes and none is open, but the map is", async () => {
    const { shell, asked, edit } = await show();
    await shell.session.open("C:\\A.w3x");
    edit();
    flushSync();
    await fireEvent.click(inSwitch("Campaign Editor"));
    const closing = shell.session.mayClose();
    const dialog = within(await screen.findByRole("dialog"));
    expect(dialog.getByText(/^The map has unsaved changes/)).toBeTruthy();
    expect(shell.opened).toBe("map");
    await fireEvent.click(dialog.getByRole("button", { name: "Cancel" }));
    expect(await closing).toBe(false);
    expect(asked("map.save")).toEqual([]);
  });

  it("is made where the user says, and opens", async () => {
    const make = ({ path }: { path: string | null }) =>
      path === null ? refused("noDialogs") : answered(saga);
    const { shell, asked } = await show({ "newMap.campaign": make });
    await fireEvent.click(await screen.findByRole("button", { name: "New Campaign…" }));
    const dialog = within(await screen.findByRole("dialog", { name: "New campaign" }));
    await fireEvent.input(dialog.getByRole("textbox"), { target: { value: "C:\\Saga" } });
    await fireEvent.click(dialog.getByRole("button", { name: "Create" }));
    await waitFor(() => expect(shell.map?.info.isCampaign).toBe(true));
    expect(asked("newMap.campaign")).toEqual([{ path: null }, { path: "C:\\Saga" }]);
  });
});
