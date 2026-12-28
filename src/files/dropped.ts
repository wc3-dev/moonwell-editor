import { type ImportedFile, importRules, type NewImport, part } from "../bridge/index.ts";
import { inFolder } from "./table.ts";

/** Files that the browser was handed, such as those dropped on the page. It does not say where they are on the computer. */

const messages = part("imports");

/** A file to import, and how the core gets what is in it. */
export type Found = { path: string; read: () => Promise<Omit<NewImport, "path">> };

/** How much of a file goes in one message. It is three quarters of what that has as text. */
const piece = 3 * 2 ** 20;

/** Whether something that is dragged over the page has files in it from outside. */
export const hasFiles = (event: DragEvent): boolean =>
  event.dataTransfer?.types.includes("Files") ?? false;

/** Where a file or a folder goes that is imported into a folder: some have a place of their own in a map. */
function placeOf(folder: string, name: string): string {
  const own = importRules.roots.some((root) => root.toLowerCase() === name.toLowerCase());
  return own ? name : inFolder(folder, name);
}

/**
 * The files dropped, with the paths they get in the map: a folder comes with its name and all that is in it. What starts with a
 * dot is left out. It has to be called while the drop is told of, as the browser forgets the files after that.
 */
export async function dropped(data: DataTransfer, folder: string): Promise<Found[]> {
  const files = [...data.items].filter(({ kind }) => kind === "file");
  // What is dragged out of another program can be a file that is nowhere on the computer, which has no entry.
  const given = files.map((item) => item.webkitGetAsEntry() ?? item.getAsFile());
  const found: Found[] = [];
  for (const each of given) {
    if (each instanceof File) found.push(foundFile(inFolder(folder, each.name), async () => each));
    else if (each?.isDirectory) await gather(each, placeOf(folder, each.name), found);
    else if (each) await gather(each, inFolder(folder, each.name), found);
  }
  return found;
}

const foundFile = (path: string, open: () => Promise<File>): Found => ({
  path,
  read: async () => ({ upload: await upload(await open()) }),
});

async function gather(entry: FileSystemEntry, path: string, found: Found[]): Promise<void> {
  if (entry.isFile) {
    const open = () =>
      new Promise<File>((resolve, reject) => (entry as FileSystemFileEntry).file(resolve, reject));
    found.push(foundFile(path, open));
    return;
  }
  const reader = (entry as FileSystemDirectoryEntry).createReader();
  while (true) {
    // It gives some at a time, and none once it has given all.
    const some = await new Promise<FileSystemEntry[]>((resolve, reject) =>
      reader.readEntries(resolve, reject),
    );
    if (some.length === 0) return;
    for (const inside of some) {
      if (!inside.name.startsWith(".")) await gather(inside, `${path}\\${inside.name}`, found);
    }
  }
}

/** Hands a file to the core piece by piece, and gives the number it has there. */
async function upload(file: File): Promise<number> {
  let number: number | null = null;
  let at = 0;
  do {
    number = await messages.upload({
      bytes: await textOf(file.slice(at, at + piece)),
      upload: number,
    });
    at += piece;
  } while (at < file.size);
  return number;
}

/** Bytes in base 64, as the browser makes it: for a large file that is many times as fast as on the page. */
function textOf(bytes: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(`${reader.result}`.replace(/^[^,]*,?/, ""));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(bytes);
  });
}

/**
 * What a drag of the map's own files carries, from the table to a folder. Another window of the editor has another map, and can have
 * files dragged here too, so each page has a type of its own.
 */
const own = `application/x-moonwell-files-${Math.random().toString(36).slice(2)}`;

export function carry(event: DragEvent, files: readonly ImportedFile[]): void {
  if (!event.dataTransfer) return;
  event.dataTransfer.effectAllowed = "move";
  event.dataTransfer.setData(own, String(files.length));
}

export const hasOwn = (event: DragEvent): boolean =>
  event.dataTransfer?.types.includes(own) ?? false;
