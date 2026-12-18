import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { mountApp } from '@/test/mountApp'
import ImportStart from './ImportStart.vue'
import { startImportOf, startTextImportOf } from './importSource'

vi.mock('./importSource', async (original) => ({
  ...(await original<typeof import('./importSource')>()),
  startImportOf: vi.fn(async () => ({ id: 'i1' })),
  startTextImportOf: vi.fn(async () => ({ id: 'i2' })),
}))
vi.mock('./ImportQueue.vue', () => ({ default: { render: () => null } }))
vi.mock('./ImportBookmark.vue', () => ({ default: { render: () => null } }))

async function open(path: string) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/recipes/import', name: 'import-start', component: ImportStart },
      { path: '/recipes/import/:importId', name: 'import', component: { render: () => null } },
    ],
  })
  await router.push(path)
  await router.isReady()
  const page = mountApp(() => h(ImportStart), { plugins: [pinia, router] })
  await flushPromises()
  return { router, page }
}
const field = (name: string) => document.body.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[name="${name}"]`)

beforeEach(() => {
  document.body.innerHTML = ''
  vi.clearAllMocks()
})

describe('the import page opened by a share', () => {
  it('fills the address, starts nothing, and leaves no query behind', async () => {
    const { router } = await open('/recipes/import?title=Lemon%20tart&text=https%3A%2F%2Fexample.org%2Flemon-tart')
    expect(field('url')!.value).toBe('https://example.org/lemon-tart')
    expect(startImportOf).not.toHaveBeenCalled()
    expect(router.currentRoute.value.fullPath).toBe('/recipes/import')
  })

  it('starts the import on the press as a pasted address does', async () => {
    const { router } = await open('/recipes/import?text=https%3A%2F%2Fexample.org%2Flemon-tart')
    document.body.querySelector<HTMLButtonElement>('button[type="submit"]')!.click()
    await flushPromises()
    expect(startImportOf).toHaveBeenCalledExactlyOnceWith('https://example.org/lemon-tart')
    expect(router.currentRoute.value.name).toBe('import')
  })

  it('fills the pasted text from a caption with no address', async () => {
    const { router } = await open('/recipes/import?title=Grandma%27s%20soup&text=2%20carrots')
    expect(field('text')!.value).toBe("Grandma's soup\n\n2 carrots")
    expect(startTextImportOf).not.toHaveBeenCalled()
    expect(router.currentRoute.value.fullPath).toBe('/recipes/import')
  })

  it('opens as before with nothing shared, and keeps ?source=text', async () => {
    const { router } = await open('/recipes/import?source=text')
    expect(field('text')!.value).toBe('')
    expect(router.currentRoute.value.fullPath).toBe('/recipes/import?source=text')
  })
})
