import type { App } from 'vue'
import type { Router } from 'vue-router'

/** Leaves the splash from index.html on screen until the router has settled on a first page, or failed to. */
export function mountWhenReady(app: App, router: Router, root: Element | string) {
  const mount = () => void app.mount(root)
  router.isReady().then(mount, mount)
}
