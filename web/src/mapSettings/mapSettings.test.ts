// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { PlayersView } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { menuOf, sectionLooks, sections } from "./sections.ts";
import { FakeSettings, showSettings } from "./testing.ts";

afterEach(cleanup);

const menu = () => screen.findByRole("listbox", { name: "Map Settings" });
const show = async (name: string) =>
  fireEvent.click(within(await menu()).getByRole("option", { name }));
const stage = (name: string) => screen.findByRole("region", { name });
const type = async (name: string, value: string) => {
  await fireEvent.input(await screen.findByRole("textbox", { name }), { target: { value } });
  sendTyped();
};
const pick = async (name: string, choice: string) => {
  const box = await screen.findByRole("combobox", { name });
  box.focus();
  await fireEvent.keyDown(box, { key: "Enter" });
  const option = await waitFor(() => {
    const options = screen.getAllByRole("option", { hidden: true });
    const found = options.find((each) => each.textContent?.trim() === choice);
    if (!found) throw new Error(`${name} has no ${choice}`);
    return found;
  });
  await fireEvent.pointerUp(option);
};

describe("the map's settings", () => {
  it("has every section once, each with a name and an icon", () => {
    expect(new Set(sections).size).toBe(sections.length);
    expect(sections.toSorted()).toEqual(Object.keys(sectionLooks).toSorted());
    expect(new Set(sections.map((section) => sectionLooks[section].icon)).size).toBe(
      sections.length,
    );
    expect(menuOf("map").map(({ name }) => name)).toEqual(["Map", "Players", "Technology", "Game"]);
    expect(menuOf("campaign").map(({ name }) => name)).toEqual(["Campaign", "Game"]);
  });

  it("shows a section with what the map changes and what there is to know", async () => {
    showSettings();

    const section = await stage("Description");
    await within(section).findByText("Map Version: 7 · 1 field changed");
    expect(within(section).getByRole("textbox", { name: "Name" })).toHaveProperty("value", "Mine");
    expect(within(section).getByRole("textbox", { name: "Description" }).tagName).toBe("TEXTAREA");
  });

  it("is off while another map opens, which would get what is set", () => {
    const { settings, subject } = showSettings();
    expect(subject.settings?.ready?.()).toBe(true);
    Object.assign(settings.shell, { opening: true });
    expect(subject.settings?.ready?.()).toBe(false);
  });

  it("sets a value, and chooses from the lists of the section", async () => {
    const { settings } = showSettings();
    await type("Name", "Yours");
    await waitFor(() =>
      expect(settings.asked("set")).toEqual([
        { sheet: "description", values: [{ field: "name", level: 0, value: "Yours" }] },
      ]),
    );

    await show("Options");
    await pick("Script Language", "Lua");
    await waitFor(() =>
      expect(settings.asked("set")[1]).toEqual({
        sheet: "options",
        values: [{ field: "language", level: 0, value: "1" }],
      }),
    );
  });

  it("puts all of a section back, once something of it is changed", async () => {
    const { settings } = showSettings();
    const reset = await screen.findByRole<HTMLButtonElement>("button", { name: "Reset All" });
    await waitFor(() => expect(reset.disabled).toBe(false));
    await fireEvent.click(reset);
    await waitFor(() => expect(settings.said[0]?.text).toBe("Description is back to the standard"));
    expect(settings.asked("reset")).toEqual([{ sheet: "description" }]);

    await show("Options");
    await stage("Options");
    await waitFor(() =>
      expect(screen.getByRole<HTMLButtonElement>("button", { name: "Reset All" }).disabled).toBe(
        true,
      ),
    );
  });

  it("says why a section cannot be edited", async () => {
    const settings = new FakeSettings();
    const { description } = settings.sheets;
    if (description) description.readOnly = "The map has no info.";
    showSettings(settings);
    await screen.findByText("Read only: The map has no info.");
  });

  it("opens where it was left from the File menu, and on each section by a command in none", async () => {
    const { settings, subject, run } = showSettings();
    const [whole, ...commands] = subject.everywhere ?? [];
    expect([whole?.id, whole?.menu, whole?.keys]).toEqual(["mapSettings", "file.4", ["Ctrl+."]]);
    expect(commands.map(({ id }) => id)).toEqual(
      sections.map((section) => sectionLooks[section].command),
    );
    expect(commands.filter(({ menu }) => menu !== undefined)).toEqual([]);
    run("mapWater");
    settings.shell.showSettings(null);
    run("mapSettings");
    expect([settings.shows, subject.settings?.shown]).toEqual([true, "water"]);
    for (const section of menuOf("map").flatMap(({ entries }) => entries.map(({ id }) => id))) {
      run(sectionLooks[section].command);
      const { name } = sectionLooks[section];
      await stage(name);
      expect(
        within(await menu())
          .getByRole("option", { selected: true })
          .textContent?.trim(),
      ).toBe(name);
    }
  });

  it("has a campaign's own settings while one is open, and sets them there", async () => {
    const { settings, subject, run } = showSettings(new FakeSettings(true), "campaignDescription");
    const section = await stage("Description");
    await within(section).findByText("Campaign Version: 3 · 1 field changed");
    const own = await screen.findByRole("listbox", { name: "Campaign Settings" });
    const names = within(own).getAllByRole("option");
    expect(names.map((option) => option.textContent?.trim())).toEqual([
      ...["Description", "Campaign Screen", "Gameplay Constants", "Game Interface"],
    ]);
    const ofMaps = subject.everywhere?.filter(({ of }) => of === "map") ?? [];
    expect(ofMaps).toHaveLength(14);
    expect(subject.settings?.name).toBe("Campaign Settings");
    expect(subject.everywhere?.[0]?.name).toBe("Campaign Settings");

    await type("Author", "Me");
    await waitFor(() =>
      expect(settings.asked("campaign.set")).toEqual([
        { values: [{ field: "author", level: 0, value: "Me" }] },
      ]),
    );
    await fireEvent.click(within(section).getByRole("button", { name: "Reset All" }));
    await waitFor(() =>
      expect(settings.asked("campaign.set").at(-1)).toEqual({
        values: [{ field: "name", level: 0, value: null }],
      }),
    );
    run("campaignScreen");
    await within(await stage("Campaign Screen")).findByText("Terrain Fog");
  });

  it("goes through its menu by the arrow keys", async () => {
    showSettings();
    await fireEvent.keyDown(await menu(), { key: "ArrowDown" });
    await stage("Options");
    await fireEvent.keyDown(await menu(), { key: "End" });
    await stage("Game Interface");
  });

  it("has what the terrain page shows of the ground, and tells it when the window closes", async () => {
    const { closed, unmount } = showSettings();
    await show("Size");
    within(await stage("Size")).getByText("The size");
    expect(screen.queryByRole("button", { name: "Reset All" })).toBeNull();
    await show("Tileset");
    within(await stage("Tileset")).getByText("The tileset");
    expect(closed).not.toHaveBeenCalled();
    unmount();
    expect(closed).toHaveBeenCalledOnce();
  });
});

describe("the players", () => {
  const rows = () => within(screen.getByRole("table", { name: "Players" })).getAllByRole("row");

  it("has all that a map can have, and what goes with those that it has", async () => {
    showSettings();
    await show("Players");
    await waitFor(() => expect(rows()).toHaveLength(25));
    expect(screen.queryByRole("combobox", { name: "Race of player 2" })).not.toBeNull();
    expect(screen.queryByRole("combobox", { name: "Race of player 3" })).toBeNull();
    expect(screen.queryByRole("combobox", { name: "Controller of player 3" })).not.toBeNull();
  });

  it("adds one with who plays it, names it and moves it", async () => {
    const { settings } = showSettings();
    await show("Players");
    await pick("Controller of player 3", "Computer");
    await type("Name of player 1", "Red");
    await pick("Force of player 1", "Them");
    await waitFor(() => expect(settings.asked("movePlayers")).toHaveLength(1));
    expect(settings.asked("setPlayers")).toEqual([
      { players: [{ number: 2, controller: "computer" }] },
      { players: [{ number: 0, name: "Red" }] },
    ]);
    expect(settings.asked("movePlayers")).toEqual([{ players: [0], force: 1 }]);
  });

  it("sets a race, and whether the start location is fixed", async () => {
    const { settings } = showSettings();
    await show("Players");
    await pick("Race of player 1", "Undead");
    await fireEvent.click(await screen.findByRole("button", { name: "Fixed Start of player 2" }));
    await waitFor(() =>
      expect(settings.asked("setPlayers")).toEqual([
        { players: [{ number: 0, race: "undead" }] },
        { players: [{ number: 1, fixedStart: true }] },
      ]),
    );
  });

  it("says why the core refuses", async () => {
    const settings = new FakeSettings();
    settings.answers.setPlayers = () => refused("badText", "Too long.");
    showSettings(settings);
    await show("Players");
    await type("Name of player 1", "A long one");
    await waitFor(() => expect(settings.said).toEqual([{ text: "Too long.", warn: true }]));
  });
});

describe("the forces", () => {
  it("takes what needs another along with it", async () => {
    const { settings } = showSettings();
    await show("Forces");
    const force = await screen.findByRole("region", { name: "Us" });
    await fireEvent.click(within(force).getByRole("button", { name: "Shared Vision" }));
    await waitFor(() =>
      expect(settings.asked("setForce")).toEqual([{ force: 0, shares: ["allied"] }]),
    );
  });

  it("moves a player, and adds and deletes a force", async () => {
    const { settings } = showSettings();
    await show("Forces");
    const them = await screen.findByRole("region", { name: "Them" });
    await fireEvent.click(within(them).getByRole("button", { name: /Player 1/ }));
    await fireEvent.click(within(them).getByRole("button", { name: /Player 2/ }));
    await waitFor(() =>
      expect(settings.asked("movePlayers")).toEqual([{ players: [0], force: 1 }]),
    );
    await fireEvent.click(screen.getByRole("button", { name: "Delete Them" }));
    await waitFor(() => expect(settings.asked("removeForce")).toEqual([{ force: 1 }]));
    await fireEvent.click(screen.getByRole("button", { name: "New Force" }));
    await waitFor(() => expect(settings.asked("addForce")).toHaveLength(1));
  });

  it("shares both of two things that are switched on one right after the other", async () => {
    const { settings } = showSettings();
    settings.answers.setForce = () => {
      settings.change(() => {
        const [us, them] = settings.players.forces;
        const forces = [us, { ...them, shares: ["allied"] }] as PlayersView["forces"];
        settings.players = { ...settings.players, forces };
      });
      return answered();
    };
    await show("Forces");
    const them = await screen.findByRole("region", { name: "Them" });
    within(them).getByRole("button", { name: "Allied" }).click();
    within(them).getByRole("button", { name: "Allied Victory" }).click();
    await waitFor(() =>
      expect(settings.asked("setForce")).toEqual([
        { force: 1, shares: ["allied"] },
        { force: 1, shares: ["allied", "alliedVictory"] },
      ]),
    );
  });

  it("shows none for a map without its own", async () => {
    const settings = new FakeSettings();
    settings.players = { ...settings.players, customForces: false };
    showSettings(settings);
    await show("Forces");
    await fireEvent.click(await screen.findByRole("button", { name: "Custom Forces" }));
    await waitFor(() => expect(settings.asked("useForces")).toEqual([{ custom: true }]));
    expect(screen.queryByRole("region", { name: "Us" })).toBeNull();
    expect(screen.getByRole<HTMLButtonElement>("button", { name: "New Force" }).disabled).toBe(
      true,
    );
  });
});

describe("the start priorities", () => {
  it("goes from none over low to high", async () => {
    const { settings } = showSettings();
    await show("Start Priorities");
    await fireEvent.click(
      await screen.findByRole("button", { name: "Player 1 near Player 2: Low" }),
    );
    await fireEvent.click(screen.getByRole("button", { name: "Player 2 far from Player 1: None" }));
    await waitFor(() =>
      expect(settings.asked("setPriorities")).toEqual([
        { enemies: false, priorities: [{ player: 0, other: 1, priority: "high" }] },
        { enemies: true, priorities: [{ player: 1, other: 0, priority: "low" }] },
      ]),
    );
  });

  it("goes on from the first of two quick presses", async () => {
    const { settings } = showSettings();
    settings.answers.setPriorities = () => {
      settings.change(() => {
        settings.players = {
          ...settings.players,
          allyPriorities: [{ player: 1, other: 0, priority: "low" }],
        };
      });
      return answered();
    };
    await show("Start Priorities");
    const near = await screen.findByRole("button", { name: "Player 2 near Player 1: None" });
    near.click();
    near.click();
    await waitFor(() =>
      expect(settings.asked("setPriorities")).toEqual([
        { enemies: false, priorities: [{ player: 1, other: 0, priority: "low" }] },
        { enemies: false, priorities: [{ player: 1, other: 0, priority: "high" }] },
      ]),
    );
  });

  it("says that it needs two", async () => {
    const settings = new FakeSettings();
    settings.players = { ...settings.players, players: settings.players.players.slice(1) };
    showSettings(settings);
    await show("Start Priorities");
    await screen.findByText(/need two players or more/);
  });
});

describe("the technology", () => {
  const row = (name: string) =>
    screen
      .getAllByRole("treeitem")
      .find((each) => each.getAttribute("aria-label")?.startsWith(`${name},`)) as HTMLElement;
  const states = (name: string) =>
    [...row(name).querySelectorAll<HTMLElement>("[data-state]")].map((cell) => cell.dataset.state);
  const cell = (name: string, column: number) =>
    row(name).querySelectorAll("[data-state]")[column] as HTMLElement;
  const shown = async (section: string) => {
    await show(section);
    return screen.findByRole("tree", { name: section });
  };

  it("counts what is in a group", async () => {
    showSettings();
    await shown("Techtree");
    await screen.findByText("1 changed");
    expect(states("Standard Units")).toEqual(["mixed", "mixed", "available"]);
    expect(states("Orc")).toEqual(["available", "available", "available"]);
    await fireEvent.dblClick(row("Human"));
    expect(states("Footman")).toEqual(["mixed", "unavailable", "available"]);
  });

  it("turns all of a group, and all the rows chosen", async () => {
    const { settings } = showSettings();
    await shown("Techtree");
    await fireEvent.click(cell("Human", 2));
    await waitFor(() =>
      expect(settings.asked("setTech")[0]).toEqual({
        kind: "techtree",
        ids: ["hfoo", "hpea"],
        players: [1],
        available: false,
      }),
    );

    await fireEvent.dblClick(row("Human"));
    await fireEvent.click(row("Peasant"));
    await fireEvent.click(row("Orc"), { ctrlKey: true });
    await fireEvent.click(cell("Peasant", 0));
    await waitFor(() =>
      expect(settings.asked("setTech")[1]).toEqual({
        kind: "techtree",
        ids: ["hpea", "ogru"],
        players: [0, 1],
        available: false,
      }),
    );
  });

  it("has the levels of an upgrade, which can be there from the start", async () => {
    const { settings } = showSettings();
    await shown("Upgrades");
    await fireEvent.dblClick(row("Human"));
    await fireEvent.dblClick(row("Swords"));
    expect(states("Swords")).toEqual(["mixed", "available", "mixed"]);
    expect(states("Level 1")).toEqual(["mixed", "available", "researched"]);

    await fireEvent.click(cell("Level 2", 2));
    await fireEvent.click(cell("Defend", 1));
    await fireEvent.click(cell("Level 1", 2));
    await waitFor(() =>
      expect(settings.asked("setUpgrades")).toEqual([
        { upgrades: [{ id: "Rhme", level: 2 }], players: [1], state: "researched" },
        { upgrades: [{ id: "Rhde" }], players: [0], state: "researched" },
        { upgrades: [{ id: "Rhme", level: 1 }], players: [1], state: "unavailable" },
      ]),
    );
  });

  it("goes by the keys: along the columns, and Space turns", async () => {
    const { settings } = showSettings();
    const tree = await shown("Abilities");
    for (const key of ["ArrowDown", "ArrowDown", "ArrowRight", "ArrowDown", "ArrowRight", " "]) {
      await fireEvent.keyDown(tree, { key });
    }
    await waitFor(() =>
      expect(settings.asked("setTech")).toEqual([
        { kind: "abilities", ids: ["AHhb"], players: [0], available: false },
      ]),
    );
  });

  it("goes on from the first of two quick presses", async () => {
    const { settings } = showSettings();
    settings.answers.setTech = () => {
      settings.change(() => {
        settings.technology = {
          ...settings.technology,
          unavailable: [{ id: "AHhb", players: [0, 1] }],
        };
      });
      return { ok: true, result: null };
    };
    const tree = await shown("Abilities");
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    await fireEvent.keyDown(tree, { key: " " });
    await fireEvent.keyDown(tree, { key: " " });
    await waitFor(() =>
      expect(settings.asked("setTech")).toMatchObject([{ available: false }, { available: true }]),
    );
  });

  it("makes what was pressed also when another section shows by then", async () => {
    const { settings } = showSettings();
    settings.answers.setTech = () => {
      settings.change(() => {
        settings.technology = {
          ...settings.technology,
          unavailable: [{ id: "AHhb", players: [0, 1] }],
        };
      });
      return answered();
    };
    const tree = await shown("Abilities");
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    void fireEvent.keyDown(tree, { key: " " });
    void fireEvent.keyDown(tree, { key: " " });
    await show("Techtree");
    await waitFor(() =>
      expect(settings.asked("setTech")).toEqual([
        { kind: "abilities", ids: ["AHhb"], players: [0, 1], available: false },
        { kind: "abilities", ids: ["AHhb"], players: [0, 1], available: true },
      ]),
    );
  });

  it("shows only what the map changes, and what the filter leaves", async () => {
    const { run } = showSettings();
    await shown("Techtree");
    run("changedOnly");
    await waitFor(() => expect(screen.getAllByRole("treeitem")).toHaveLength(3));
    run("clearFilters");
    await fireEvent.input(screen.getByRole("textbox", { name: "Filter objects" }), {
      target: { value: "grunt" },
    });
    await waitFor(() => expect(row("Grunt")).toBeDefined());
    expect(row("Human")).toBeUndefined();
  });

  it("turns of a group only what shows", async () => {
    const { settings, run } = showSettings();
    await shown("Techtree");
    run("changedOnly");
    await waitFor(() => expect(screen.getAllByRole("treeitem")).toHaveLength(3));
    await fireEvent.click(cell("Human", 2));
    await waitFor(() => expect(settings.asked("setTech")).toMatchObject([{ ids: ["hfoo"] }]));
  });

  it("puts a kind back only when the map has its own", async () => {
    const { settings } = showSettings();
    await shown("Abilities");
    const reset = () => screen.getByRole<HTMLButtonElement>("button", { name: "Reset All" });
    expect(reset().disabled).toBe(true);
    await shown("Upgrades");
    await fireEvent.click(reset());
    await waitFor(() => expect(settings.asked("resetTechnology")).toEqual([{ kind: "upgrades" }]));
  });
});
