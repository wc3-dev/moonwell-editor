/**
 * Every shader in the compiler of a real browser, as nothing else in the tests has one: an installed Chrome or Edge writes what it
 * says of them into a page that it prints. Without a card, as on GitHub, it compiles them for the processor.
 */
import { execFile } from "node:child_process";
import { existsSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { promisify } from "node:util";
import { expect, it } from "vitest";
import { type Shaders, startPrograms } from "./program.ts";

// The modules of every pass, which name their shaders as they load.
import.meta.glob(["./*.ts", "!./*.test.ts"], { eager: true });

const browser = [
  process.env.CHROME_PATH ?? "",
  "/usr/bin/google-chrome",
  "/usr/bin/chromium",
  "C:/Program Files/Google/Chrome/Application/chrome.exe",
  "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
].find(existsSync);

/** The sources that a card is given of every program, by whether the context blends in linear light. */
function sources(light: boolean): Shaders[] {
  const given: string[] = [];
  const taken = { shaderSource: (_: unknown, source: string) => given.push(source) };
  const gl = new Proxy(taken, {
    get: (own, name) => own[name as keyof typeof own] ?? (() => ({})),
  });
  startPrograms(gl as unknown as WebGL2RenderingContext, light);
  return given.flatMap((source, at) => (at % 2 ? [[given[at - 1] ?? "", source] as const] : []));
}

/** What the browser says of each program that is wrong, or that it has no WebGL. It runs in the page. */
function complaints(programs: Shaders[]): string[] {
  const gl = document.createElement("canvas").getContext("webgl2");
  if (!gl) return ["The browser has no WebGL 2."];
  const drawsMany = gl.getExtension("WEBGL_multi_draw") !== null;
  return programs.flatMap((sources) => {
    const program = gl.createProgram();
    const shaders = sources.map((source, at) => {
      const shader = gl.createShader(at ? gl.FRAGMENT_SHADER : gl.VERTEX_SHADER) as WebGLShader;
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      gl.attachShader(program, shader);
      return shader;
    });
    gl.linkProgram(program);
    const links = gl.getProgramParameter(program, gl.LINK_STATUS);
    // The number of a draw comes from the card where it can draw many at once, and no one sets it there.
    const counts = drawsMany && sources[0].includes("uniform int drawn;");
    const sets = links && counts && gl.getUniformLocation(program, "drawn");
    if (links && !sets) return [];
    const logs = [
      ...shaders.map((each) => gl.getShaderInfoLog(each)),
      gl.getProgramInfoLog(program),
    ];
    return [sets ? "It waits for the number of its draw." : logs.join("\n"), ...sources];
  });
}

// GitHub has a browser, and has to say so when it has none any more.
it.skipIf(!browser && !process.env.CI)(
  "the shaders all compile in a browser",
  { timeout: 120_000 },
  async () => {
    const programs = [...sources(false), ...sources(true)];
    expect(programs.length).toBeGreaterThan(30);
    const folder = mkdtempSync(join(tmpdir(), "moonwell-shaders-"));
    const given = JSON.stringify(programs).replaceAll("<", "\\u003c");
    const page = join(folder, "page.html");
    writeFileSync(
      page,
      `<pre></pre><script>document.querySelector("pre").textContent =
        "said:" + encodeURIComponent(JSON.stringify((${complaints})(${given}))) + ":";</script>`,
    );
    const args = ["--headless=new", "--enable-unsafe-swiftshader", "--no-first-run"];
    args.push(`--user-data-dir=${join(folder, "profile")}`, "--dump-dom", `file://${page}`);
    try {
      const { stdout } = await promisify(execFile)(browser ?? "google-chrome", args);
      const said = /said:([^:]*):/.exec(stdout)?.[1];
      expect(JSON.parse(decodeURIComponent(said ?? '"The page did not run."'))).toEqual([]);
    } finally {
      rmSync(folder, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 });
    }
  },
);
