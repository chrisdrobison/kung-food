import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { routes } from '@/router'
import { mountApp } from '@/test/mountApp'
import { stubViewport } from '@/test/viewport'
import AppShell from './AppShell.vue'

const destinations = ['Recipes', 'Plan', 'Pantry', 'List']

async function mountShell(width: number, path = '/recipes') {
  const viewport = stubViewport(width)
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(path)
  const wrapper = mountApp(() => h(AppShell), { plugins: [createPinia(), router] })
  await flushPromises()
  const nav = () => wrapper.root.querySelector<HTMLElement>('nav[aria-label="Main"]')
  const links = () => [...(nav()?.querySelectorAll('a') ?? [])]
  const main = () => wrapper.root.querySelector('main')!
  return { viewport, router, wrapper, nav, links, main }
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe.each([
  ['desktop', 1280],
  ['phone', 390],
])('AppShell on %s', (_name, width) => {
  it('has one navigation landmark listing the four destinations in order', async () => {
    const { wrapper, links } = await mountShell(width)
    expect(wrapper.root.querySelectorAll('nav')).toHaveLength(1)
    expect(links().map((a) => a.textContent?.trim())).toEqual(destinations)
  })

  it('marks only the current destination', async () => {
    const { links } = await mountShell(width, '/pantry')
    const current = links().filter((a) => a.getAttribute('aria-current') === 'page')
    expect(current.map((a) => a.textContent?.trim())).toEqual(['Pantry'])
  })

  it('keeps Recipes marked on a recipe page', async () => {
    const { links } = await mountShell(width, '/recipes/sample-lentil-soup')
    expect(links()[0]!.getAttribute('aria-current')).toBe('page')
  })

  it('changes the main content when a destination is activated', async () => {
    const { links, main, router } = await mountShell(width)
    expect(main().querySelector('h1')?.textContent).toBe('Recipes')
    links()[1]!.click()
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/plan')
    expect(main().querySelector('h1')?.textContent).toBe('Plan')
    expect(links()[1]!.getAttribute('aria-current')).toBe('page')
    expect(links()[0]!.hasAttribute('aria-current')).toBe(false)
  })

  it('offers a skip link that moves focus to the main content', async () => {
    const { wrapper, main } = await mountShell(width)
    const skip = [...wrapper.root.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Skip to content')!
    skip.click()
    expect(document.activeElement).toBe(main())
  })

  it('has a single main landmark', async () => {
    const { wrapper } = await mountShell(width)
    expect(wrapper.root.querySelectorAll('main')).toHaveLength(1)
  })
})

describe('AppShell arrangement', () => {
  it('puts the navigation in a sidebar on a wide window and a bottom bar on a narrow one', async () => {
    const wide = await mountShell(1280)
    expect(wide.wrapper.root.querySelector('[data-shell="desktop"]')).not.toBeNull()
    expect(wide.wrapper.root.querySelector('[data-shell="phone"]')).toBeNull()
    wide.wrapper.unmount()

    const narrow = await mountShell(390)
    expect(narrow.wrapper.root.querySelector('[data-shell="phone"]')).not.toBeNull()
    expect(narrow.wrapper.root.querySelector('[data-shell="desktop"]')).toBeNull()
  })

  it('switches arrangement when the window is resized, keeping the page', async () => {
    const { viewport, wrapper, nav } = await mountShell(1280, '/plan')
    expect(wrapper.root.querySelector('[data-shell="desktop"]')).not.toBeNull()
    viewport.resize(390)
    await flushPromises()
    expect(wrapper.root.querySelector('[data-shell="phone"]')).not.toBeNull()
    expect(nav()!.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('Plan')
  })
})
