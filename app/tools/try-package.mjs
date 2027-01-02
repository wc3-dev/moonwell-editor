// try-package.mjs <port> <folder for pictures> change|look: works the page of a running editor over the browser's debugging port, for
// try-package.ps1. "change" waits until the map is drawn, gives it another name and saves it; "look" waits until it shows that name.
import { writeFileSync } from "node:fs";

const [port, folder, what] = process.argv.slice(2);
const name = "Tried Before Release";
const faults = [];
const wait = (ms) => new Promise((done) => setTimeout(done, ms));

async function page() {
  for (let tries = 0; tries < 200; tries++) {
    const all = await fetch(`http://127.0.0.1:${port}/json`).then((answer) => answer.json(), () => []);
    const found = all.find(({ type, webSocketDebuggerUrl }) => type === "page" && webSocketDebuggerUrl);
    if (found) return found;
    await wait(150);
  }
  throw new Error("The program has no page to talk to. One that an administrator starts takes no debugging port.");
}

const socket = new WebSocket((await page()).webSocketDebuggerUrl);
await new Promise((done, failed) => {
  socket.onopen = done;
  socket.onerror = failed;
});
let last = 0;
const waiting = new Map();
socket.onmessage = ({ data }) => {
  const { id, method, params, result, error } = JSON.parse(data);
  if (id) waiting.get(id)?.(error ? Promise.reject(new Error(error.message)) : result);
  else if (method === "Runtime.exceptionThrown")
    faults.push(params.exceptionDetails.exception?.description ?? params.exceptionDetails.text);
  else if (method === "Runtime.consoleAPICalled" && ["error", "warning"].includes(params.type))
    faults.push(params.args.map(({ value, description }) => value ?? description).join(" "));
  else if (method === "Log.entryAdded" && params.entry.level === "error")
    faults.push(`${params.entry.text} ${params.entry.url ?? ""}`);
};
const ask = (method, params = {}) =>
  new Promise((done) => {
    waiting.set(++last, done);
    socket.send(JSON.stringify({ id: last, method, params }));
  });
async function run(expression) {
  const { result, exceptionDetails } = await ask("Runtime.evaluate", { expression, returnByValue: true, awaitPromise: true });
  if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
  return result.value;
}
async function picture(file) {
  const { data } = await ask("Page.captureScreenshot", { format: "png" });
  writeFileSync(`${folder}/${file}.png`, Buffer.from(data, "base64"));
}
async function until(expression, which, seconds = 60) {
  for (const end = Date.now() + seconds * 1000; Date.now() < end; await wait(200)) {
    const found = await run(expression);
    if (found) return found;
  }
  await picture("failed");
  throw new Error(`In ${seconds} seconds it did not get to this: ${which}. ${faults.join("\n")}`);
}
async function press(key, code, number, modifiers = 0) {
  for (const type of ["rawKeyDown", "keyUp"])
    await ask("Input.dispatchKeyEvent", { type, key, code, windowsVirtualKeyCode: number, modifiers });
}
const control = 2;
const button = (label) =>
  `[...document.querySelectorAll("button")].find((each) => (each.getAttribute("aria-label") ?? each.textContent.trim()) === "${label}")`;
const nameBox = `[...document.querySelectorAll('[role=dialog] [aria-label="Name"]')].find((each) => "value" in each)`;

for (const domain of ["Runtime", "Log", "Page"]) await ask(`${domain}.enable`);
await ask("Emulation.setFocusEmulationEnabled", { enabled: true });
await until(`document.title.includes("—")`, "the map is open", 120);
await until(`performance.getEntriesByName("map models").length > 0`, "the map is drawn", 120);
await wait(800);
await picture(what);

// The middle of the map alone. A card or a shader that fails leaves one colour, of which a picture takes next to nothing.
const clip = await run(`(({ x, y, width, height }) => ({ x: x + width / 4, y: y + height / 4, width: width / 2, height: height / 2, scale: 1 }))(
  document.querySelector("canvas").getBoundingClientRect())`);
const { data } = await ask("Page.captureScreenshot", { format: "png", clip });
const bytesPerPixel = (data.length * 0.75) / (clip.width * clip.height);
if (!(bytesPerPixel > 0.1)) throw new Error(`The map is not drawn: see ${folder}/${what}.png.`);

await press(".", "Period", 190, control);
await until(`${nameBox} !== undefined`, "the map's settings show");
if (what === "change") {
  await run(`${nameBox}.focus(); ${nameBox}.select()`);
  await ask("Input.insertText", { text: name });
  await press("Enter", "Enter", 13);
  await until(`document.querySelector('[title="No unsaved changes"]') === null`, "there is something to save");
  await press("s", "KeyS", 83, control);
  await until(`document.querySelector('[title="No unsaved changes"]') !== null`, "it is saved");
} else await until(`${nameBox}.value === ${JSON.stringify(name)}`, "the map has the name that was saved", 10);
if (faults.length > 0) throw new Error(`The page wrote down errors:\n${faults.join("\n")}`);
console.log(`${what}: ${await run("document.title")}, drawn with ${bytesPerPixel.toFixed(2)} bytes a pixel.`);
await run(`${button("Close")}?.click()`).catch(() => {});
process.exit(0);
