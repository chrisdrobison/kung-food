import { createApp, h, type App } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createMemoryHistory, createRouter, RouterView, type RouteRecordRaw } from 'vue-router'
import { afterEach, describe, expect, it } from 'vitest'
import { mountWhenReady } from './mountWhenReady'

let app: App | undefined

afterEach(() => app?.unmount())

function start(guard: () => Promise<unknown>, routes: RouteRecordRaw[]) {
  document.body.innerHTML = '<div id="app"><p>Splash</p></div>'
  const root = document.querySelector('#app')!
  const router = createRouter({ history: createMemoryHistory(), routes })
  router.beforeEach(async (to) => {
    if (to.path === '/') return (await guard()) as string
  })
  app = createApp({ render: () => ['Menu', h(RouterView)] }).use(router)
  mountWhenReady(app, router, root)
  return root
}

describe('starting the app', () => {
  it('keeps the splash up until the first page is known, then shows only that page', async () => {
    let answer!: (path: string) => void
    const root = start(
      () => new Promise((resolve) => (answer = resolve)),
      [
        { path: '/', component: { render: () => 'Recipes' } },
        { path: '/sign-in', component: { render: () => 'Sign in' } },
      ],
    )
    await flushPromises()
    expect(root.textContent).toBe('Splash')

    answer('/sign-in')
    await flushPromises()
    expect(root.textContent).toBe('MenuSign in')
  })

  it('does not leave anyone on the splash when the first page cannot be loaded', async () => {
    const root = start(async () => true, [
      { path: '/', component: () => Promise.reject(new TypeError('Failed to fetch dynamically imported module')) },
    ])
    await flushPromises()
    expect(root.textContent).toBe('Menu')
  })
})
