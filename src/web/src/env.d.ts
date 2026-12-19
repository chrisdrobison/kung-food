/// <reference types="vite/client" />
/// <reference types="vite-plugin-pwa/vue" />

import 'vue-router'

declare module 'vue-router' {
  interface RouteMeta {
    public?: boolean
    admin?: boolean
    title?: string
    description?: string
  }
}
