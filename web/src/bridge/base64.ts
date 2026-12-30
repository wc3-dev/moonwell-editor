/** Bytes in the middle of a message are base 64 text, both ways. */

export function toBytes(text: string): ArrayBuffer {
  return Uint8Array.from(atob(text), (letter) => letter.charCodeAt(0)).buffer;
}

export function toText(bytes: ArrayLike<number>): string {
  let letters = "";
  for (let at = 0; at < bytes.length; at++) letters += String.fromCharCode(bytes[at] ?? 0);
  return btoa(letters);
}
