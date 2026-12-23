import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import ui from '@nuxt/ui/vite'
import { VitePWA } from 'vite-plugin-pwa'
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
    VitePWA({
      registerType: 'prompt',
      injectRegister: false,
      includeAssets: ['icon.svg', 'apple-touch-icon.png'],
      manifest: {
        id: '/',
        name: 'Kung Food',
        short_name: 'Kung Food',
        description: 'Household recipes, meal planning, pantry and shopping.',
        start_url: '/',
        scope: '/',
        display: 'standalone',
        theme_color: '#173f30',
        background_color: '#ffffff',
        share_target: { action: '/recipes/import', method: 'GET', params: { title: 'title', text: 'text', url: 'url' } },
        icons: [
          { src: '/pwa-192.png', sizes: '192x192', type: 'image/png' },
          { src: '/pwa-512.png', sizes: '512x512', type: 'image/png' },
          { src: '/pwa-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      workbox: {
        globPatterns: ['**/*.{html,js,css,woff2,png,svg,webmanifest}'],
        navigateFallback: '/index.html',
        navigateFallbackDenylist: [/^\/api\//, /^\/oauth\//, /^\/\.well-known\//, /^\/c\//],
        cleanupOutdatedCaches: true,
      },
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
    reporters: ['default', 'junit'],
    outputFile: { junit: './test-results/vitest.junit.xml' },
  },
  server: {
    port: process.env.PORT ? Number(process.env.PORT) : undefined,
    strictPort: Boolean(process.env.PORT),
    // The Host is kept, so Google's redirect URI and the app share one origin in development.
    proxy: process.env.API_URL
      ? {
          '/api': { target: process.env.API_URL, ws: true },
          '/mcp': { target: process.env.API_URL },
          '/oauth': { target: process.env.API_URL },
          '/.well-known': { target: process.env.API_URL },
          '/c/': { target: process.env.API_URL },
        }
      : undefined,
  },
})
