import { defineConfig } from 'vitest/config'
import react from '@vitejs/plugin-react'
export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    restoreMocks: true,
    // Creating jsdom costs more than the tests do, so files share the threads and each gets a fresh context. A cold
    // cache can still hold a test for a few seconds; tests slower than a second are listed in the report.
    pool: 'vmThreads',
    maxWorkers: 4,
    testTimeout: 10_000,
    slowTestThreshold: 1000,
    coverage: {
      include: ['src/**/*.{ts,tsx}'],
      exclude: ['src/test/**', 'src/main.tsx', 'src/**/*.test.{ts,tsx}'],
      reporter: ['text', 'html'],
      thresholds: { statements: 80, branches: 80, functions: 80, lines: 80 },
    },
  },
})
