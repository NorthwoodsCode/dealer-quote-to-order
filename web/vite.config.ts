/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'

const target = process.env.VITE_API_PROXY_TARGET ?? 'http://localhost:5080'
const repoRoot = fileURLToPath(new URL('..', import.meta.url))

// Preview builds default to the Pages path so `vite build` and `vite preview` agree without setup;
// VITE_BASE_PATH overrides it.
const base =
  process.env.VITE_BASE_PATH ??
  (process.env.VITE_BACKEND === 'local' ? '/dealer-quote-to-order/' : '/')

export default defineConfig({
  base,
  plugins: [react()],
  resolve: {
    alias: {
      '@seed': fileURLToPath(new URL('../src/Domain/Seed', import.meta.url)),
      '@edi': fileURLToPath(new URL('../edi', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: { '/api': target, '/health': target },
    fs: { allow: [repoRoot] },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: { modules: { classNameStrategy: 'non-scoped' } },
  },
})
