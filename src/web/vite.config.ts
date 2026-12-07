import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import ui from '@nuxt/ui/vite'
import { defineConfig } from 'vitest/config'
import { appIcons } from './src/ui/icons.ts'

const nuxtUiRuntime = /[\\/]node_modules[\\/]@nuxt[\\/]ui[\\/]/

// Nuxt UI auto-imports only inside its own files. Our code, including ui/, imports it explicitly.
export default defineConfig({
  plugins: [
    vue(),
    ui({
      dts: false,
      colorMode: false,
      icon: { clientBundle: { icons: [...appIcons] } },
      ui: { colors: { primary: 'forest', secondary: 'saffron', neutral: 'sage' } },
      components: { include: [nuxtUiRuntime] },
      autoImport: { include: [nuxtUiRuntime] },
    }),
  ],
  resolve: {
    alias: [
      { find: '@', replacement: fileURLToPath(new URL('./src', import.meta.url)) },
      { find: /^@iconify\/vue$/, replacement: fileURLToPath(new URL('./src/ui/iconifyOffline.ts', import.meta.url)) },
    ],
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.test.ts'],
    setupFiles: ['./src/test/setup.ts'],
  },
  server: {
    port: process.env.PORT ? Number(process.env.PORT) : undefined,
    strictPort: Boolean(process.env.PORT),
    proxy: process.env.API_URL
      ? { '/api': { target: process.env.API_URL, changeOrigin: true } }
      : undefined,
  },
})
