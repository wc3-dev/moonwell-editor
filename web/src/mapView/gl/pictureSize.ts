/**
 * How large a picture is, by its file's header. A damaged one can say that it has any number of pixels, and a JPEG of a great many
 * is a small file: to decode it would take all the memory. The core leaves out the same ones (`Textures` there).
 */

export type Size = { width: number; height: number };

/** The most pixels of a picture that is decoded: twice as many as the largest of the game has. */
const mostPixels = 4096 * 4096;

export const isTooLarge = ({ width, height }: Size): boolean => width * height > mostPixels;

/** How long a BLP's header is, with the length of the part that the JPEGs of its images share. */
const blpHeader = 160;

/** How large the picture is that a BLP is decoded to; null when it cannot be. */
export function blpSize(bytes: Uint8Array): Size | null {
  if (bytes.length < blpHeader) return null;
  const view = new DataView(bytes.buffer, bytes.byteOffset, blpHeader);
  const at = (place: number) => view.getUint32(place, true);
  const [first, length, shared] = [at(28), at(92), at(156)];
  if (at(4) !== 0) return { width: at(12), height: at(16) };
  if (length > bytes.length || shared > bytes.length) return null;
  // A JPEG is as large as its own header says, whatever the BLP's does.
  const jpeg = new Uint8Array(shared + length);
  jpeg.set(bytes.subarray(blpHeader, blpHeader + shared));
  jpeg.set(bytes.subarray(first, first + length), shared);
  return jpegSize(jpeg);
}

/**
 * How large a JPEG is. It goes from part to part as war3-model's decoder does, which takes some lengths from what is in a part: so
 * a damaged one does not lead past the size that is decoded. Null when the decoder would not get to one.
 */
export function jpegSize(bytes: Uint8Array): Size | null {
  const byte = (at: number) => bytes[at] ?? 0;
  const two = (at: number) => (byte(at) << 8) | byte(at + 1);
  for (let at = 2; at < bytes.length; ) {
    const marker = two(at);
    const part = at + 2;
    const length = two(part);
    if (marker >= 0xffc0 && marker <= 0xffc2) {
      // No picture has more than four channels.
      return byte(part + 7) <= 4 ? { width: two(part + 5), height: two(part + 3) } : null;
    }
    if (marker === 0xffdb) {
      // Tables of 64 numbers, of one byte each or of two.
      for (at = part + 2; at < part + length; ) at += byte(at) >> 4 === 0 ? 65 : 129;
    } else if (marker === 0xffc4) {
      // Tables of 16 counts, and then as many bytes as those are together.
      for (at = part + 2; at < part + length; ) {
        const counts = bytes.subarray(at + 1, at + 17);
        at += 17 + counts.reduce((sum, count) => sum + count, 0);
      }
    } else if (marker === 0xffdd) {
      at = part + 4;
    } else if ((marker >= 0xffe0 && marker <= 0xffef) || marker === 0xfffe) {
      at = part + Math.max(length, 2);
    } else if (byte(at - 1) === 0xff && byte(at) >= 0xc0 && byte(at) <= 0xfe) {
      // The part before it was said to be one byte longer than it is.
      at--;
    } else {
      return null;
    }
  }
  return null;
}
