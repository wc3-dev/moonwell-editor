import { svelte } from "@sveltejs/vite-plugin-svelte";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [svelte()],
  resolve: { conditions: ["browser"] },
  test: {
    include: ["src/**/*.test.ts"],
    setupFiles: ["src/testing.ts"],
    // A test that goes through the whole editor takes two seconds, and three times that on a busy computer.
    testTimeout: 20_000,
  },
});
