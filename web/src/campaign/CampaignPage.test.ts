// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { sendTyped } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { CampaignData, campaign } from "./index.ts";
import { buttonOf, campaignOf, FakeCampaign, saga } from "./testing.ts";

afterEach(cleanup);

/** A campaign of three maps, the last of which no button opens. */
const threeMaps = () =>
  campaignOf(
    [buttonOf("Exile", "One.w3x"), buttonOf("|cffff0000Return|r", "Two.w3x", { visible: false })],
    ["One.w3x", "Two.w3x", "Three.w3x"],
  );

function show(view = threeMaps()) {
  const fake = new FakeCampaign(view);
  const subject = campaign(fake.shell, new CampaignData(fake.shell));
  if (subject.page) showPage(subject.page, subject.dialogs);
  const command = (id: string) => {
    const found = subject.commands.find((each) => each.id === id);
    if (!found) throw new Error(`There is no ${id}.`);
    return found;
  };
  return { fake, command };
}

const listOf = async (name: string) => within(await screen.findByRole("listbox", { name }));
const namesIn = async (name: string) =>
  (await listOf(name))
    .queryAllByRole("option")
    .map((row) => row.getAttribute("aria-label") ?? row.textContent?.trim());
const pick = async (list: string, name: string | RegExp) =>
  fireEvent.click(await (await listOf(list)).findByRole("option", { name }));
const chosen = () => screen.queryAllByRole("option", { selected: true });
const inspector = () => within(screen.getByRole("complementary", { name: "Inspector" }));
const type = async (name: string, value: string) => {
  await fireEvent.input(inspector().getByRole("textbox", { name }), { target: { value } });
  sendTyped();
};

describe("the Campaign Editor", () => {
  it("lists the maps, and the buttons as the players see them", async () => {
    show();
    await screen.findByRole("option", { name: "Exile" });
    expect(await namesIn("Maps")).toEqual(["One.w3x", "Two.w3x", "Three.w3x No button"]);
    expect(await namesIn("Buttons")).toEqual(["Exile", "Return"]);
    expect(within(screen.getByRole("option", { name: "Return" })).getByText("Hidden")).toBeTruthy();
    expect(inspector().getByText("Pick a button or a map.")).toBeTruthy();
  });

  it("says what to begin with, and why it cannot be edited", async () => {
    show(campaignOf());
    await screen.findByText("Add the campaign's maps, then a button for each.");
    cleanup();
    show({ ...campaignOf(), readOnly: "It cannot be read." });
    expect((await screen.findByRole("alert")).textContent).toContain("It cannot be read.");
    expect(screen.getByRole("button", { name: "Add maps" })).toHaveProperty("disabled", true);
  });

  it("changes a button, and says why when that is refused", async () => {
    const { fake } = show();
    await pick("Buttons", "Exile");
    await type("Title", "Home");
    await screen.findByRole("option", { name: "Home" });
    await fireEvent.click(inspector().getByRole("button", { name: "Cinematic" }));
    await waitFor(() =>
      expect(fake.asked("setButton")).toEqual([
        { button: 0, title: "Home" },
        { button: 0, cinematic: true },
      ]),
    );
    await type("Title", "refused");
    await waitFor(() => expect(fake.said).toEqual([{ text: "No such title.", warn: true }]));
  });

  it("adds a button for the map chosen, moves it and deletes it", async () => {
    const { fake, command } = show();
    await pick("Maps", /^Three/);
    await command("addButton").run();
    expect(fake.asked("addButton")).toEqual([{ map: "Three.w3x" }]);
    expect(chosen().map((row) => row.getAttribute("aria-label"))).toEqual(["Untitled Button"]);

    expect(command("lineDown").ready?.()).toBe(false);
    await command("lineUp").run();
    expect(await namesIn("Buttons")).toEqual(["Exile", "Untitled Button", "Return"]);
    expect(chosen().map((row) => row.getAttribute("aria-label"))).toEqual(["Untitled Button"]);

    await command("deleteObject").run();
    expect(await namesIn("Buttons")).toEqual(["Exile", "Return"]);
    expect(chosen().map((row) => row.getAttribute("aria-label"))).toEqual(["Return"]);
    expect(fake.said.at(-1)).toEqual({ text: "Deleted Untitled Button", warn: false });
  });

  it("moves a button and a map by a drag", async () => {
    const { fake } = show();
    // Every row is at the top here and has no height, so below that is its lower half.
    const drag = async (list: string, name: string | RegExp, onto: string | RegExp, y: number) => {
      const row = async (each: string | RegExp) =>
        (await listOf(list)).findByRole("option", { name: each });
      const [from, to] = [await row(name), await row(onto)];
      for (const [element, type] of [
        [from, "dragstart"],
        [to, "dragover"],
        [to, "drop"],
      ] as const)
        await fireEvent(
          element,
          new MouseEvent(type, { bubbles: true, cancelable: true, clientY: y }),
        );
    };
    await drag("Buttons", "Exile", "Return", 1);
    await waitFor(async () => expect(await namesIn("Buttons")).toEqual(["Return", "Exile"]));
    expect(fake.asked("moveButton")).toEqual([{ button: 0, to: 1 }]);

    await drag("Maps", /^Three/, "One.w3x", -1);
    await waitFor(() => expect(fake.asked("moveMap")).toEqual([{ map: "Three.w3x", to: 0 }]));
    expect(chosen()).toHaveLength(1);

    await drag("Buttons", "Return", "Exile", -1);
    expect(fake.asked("moveButton")).toHaveLength(1);
  });

  it("adds maps, and names those that are none", async () => {
    const { fake, command } = show();
    fake.chosen = ["C:\\Four.w3x", "C:\\Notes.txt"];
    await command("addMaps").run();
    const dialog = within(await screen.findByRole("dialog", { name: "Not all maps were added" }));
    expect(dialog.getByText(/It is no map\./)).toBeTruthy();
    expect(await namesIn("Maps")).toContain("Four.w3x No button");
    expect(fake.said.at(-1)?.text).toBe("Added 1 map");
  });

  it("asks for a path where the core has no window", async () => {
    const { fake, command } = show();
    fake.chosen = undefined;
    void command("addMaps").run();
    const dialog = within(await screen.findByRole("dialog", { name: "Add map" }));
    await fireEvent.input(dialog.getByRole("textbox"), { target: { value: "D:\\Five.w3x" } });
    await fireEvent.click(dialog.getByRole("button", { name: "Add" }));
    await waitFor(() => expect(fake.asked("addMaps").at(-1)).toEqual({ files: ["D:\\Five.w3x"] }));
    await (await listOf("Maps")).findByRole("option", { name: /Five/, selected: true });
  });

  it("exports the map chosen, and puts another in its place", async () => {
    const { fake, command } = show();
    fake.chosen = ["C:\\Two.w3x"];
    await pick("Maps", "Two.w3x");
    await command("exportFiles").run();
    expect(fake.asked("exportMap")).toEqual([{ map: "Two.w3x", file: null }]);
    expect(fake.asked("replaceMap")).toEqual([]);
    expect(fake.said.at(-1)?.text).toBe("Exported Two.w3x");

    await command("replaceFile").run();
    expect(fake.asked("replaceMap")).toEqual([{ map: "Two.w3x", file: null }]);
    expect(fake.asked("exportMap")).toHaveLength(1);
    expect(fake.said.at(-1)?.text).toBe("Replaced Two.w3x");

    // The user closes the system's dialog.
    fake.chosen = null;
    await command("exportFiles").run();
    expect(fake.said).toHaveLength(2);
  });

  it("gives a map another name, which its button follows", async () => {
    const { command } = show();
    await pick("Maps", "One.w3x");
    await command("rename").run();
    const box = await (await listOf("Maps")).findByRole("textbox", { name: "File Name" });
    await fireEvent.input(box, { target: { value: "First" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await (await listOf("Maps")).findByRole("option", { name: "First.w3x", selected: true });
    await pick("Buttons", "Exile");
    expect(inspector().getByRole("combobox", { name: "Map" }).textContent).toContain("First.w3x");
  });

  it("asks before it takes a map out that a button opens", async () => {
    const { fake, command } = show();
    await pick("Maps", /^Three/);
    await command("deleteObject").run();
    expect(fake.asked("removeMap")).toEqual([{ map: "Three.w3x" }]);

    await pick("Maps", "One.w3x");
    await command("deleteObject").run();
    const dialog = within(await screen.findByRole("dialog", { name: "Remove One.w3x?" }));
    expect(dialog.getByText("1 button opens it, and will open nothing then.")).toBeTruthy();
    await fireEvent.click(dialog.getByRole("button", { name: "Remove" }));
    await waitFor(async () => expect(await namesIn("Maps")).toEqual(["Two.w3x"]));
    expect(screen.getByTitle("The campaign does not have this map.")).toBeTruthy();
  });

  it("opens a map from its row and from its button's", async () => {
    const { fake, command } = show();
    await fireEvent.dblClick(
      await (await listOf("Maps")).findByRole("option", { name: "Two.w3x" }),
    );
    expect(command("openCampaignMap").ready?.()).toBe(false);
    await pick("Maps", "Two.w3x");
    await command("openCampaignMap").run();
    await pick("Buttons", "Exile");
    await fireEvent.keyDown(screen.getByRole("listbox", { name: "Buttons" }), { key: "Enter" });
    expect(fake.openMap.mock.calls).toEqual([[`${saga}\\Two.w3x`], [`${saga}\\One.w3x`]]);
  });

  it("goes from a map to the buttons that open it", async () => {
    show();
    await pick("Maps", "Two.w3x");
    await fireEvent.click(inspector().getByRole("button", { name: "Return" }));
    expect(chosen().map((row) => row.getAttribute("aria-label"))).toEqual(["Return"]);
  });

  it("lets go of a button that an undo took away", async () => {
    const { fake } = show();
    await pick("Buttons", "Return");
    fake.change(({ buttons }) => buttons.pop());
    await waitFor(() => expect(chosen()).toEqual([]));
    expect(inspector().getByText("Pick a button or a map.")).toBeTruthy();
  });
});
