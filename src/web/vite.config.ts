import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import ui from '@nuxt/ui/vite'
import { defineConfig } from 'vite'

const nuxtUiRuntime = /[\\/]node_modules[\\/]@nuxt[\\/]ui[\\/]/

// Nuxt UI auto-imports only inside its own files. Our code, including ui/, imports it explicitly.
export default defineConfig({
  plugins: [
    vue(),
    ui({
      dts: false,
      colorMode: false,
      ui: { colors: { primary: 'forest', secondary: 'saffron', neutral: 'sage' } },
      components: { include: [nuxtUiRuntime] },
      autoImport: { include: [nuxtUiRuntime] },
    }),
  ],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    port: process.env.PORT ? Number(process.env.PORT) : undefined,
    strictPort: Boolean(process.env.PORT),
    proxy: process.env.API_URL
      ? { '/api': { target: process.env.API_URL, changeOrigin: true } }
      : undefined,
  },
})
