import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { routes } from '@/router'
import { mountApp } from '@/test/mountApp'
import { stubViewport } from '@/test/viewport'
import AppShell from './AppShell.vue'

const tabs = ['Tonight', 'Recipes', 'Plan', 'Pantry', 'Shopping']
const side = ['Tonight', 'Recipes', 'Cookbooks', 'Plan', 'Menus', 'Pantry', 'Shopping']

async function mountShell(width: number, path = '/recipes') {
  const viewport = stubViewport(width)
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(path)
  const wrapper = mountApp(() => h(AppShell), { plugins: [createPinia(), router] })
  await flushPromises()
  const nav = () => wrapper.root.querySelector<HTMLElement>('nav[aria-label="Main"]')
  const findAllLinks = () => [...(nav()?.querySelectorAll('a') ?? [])]
  const main = () => wrapper.root.querySelector('main')!
  return { viewport, router, wrapper, nav, findAllLinks, main }
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe.each([
  ['desktop', 1280],
  ['phone', 390],
])('AppShell on %s', (_name, width) => {
  it('has one navigation landmark listing its destinations in order', async () => {
    const { wrapper, findAllLinks } = await mountShell(width)
    expect(wrapper.root.querySelectorAll('nav')).toHaveLength(1)
    expect(findAllLinks().map((a) => a.textContent?.trim())).toEqual(width >= 1024 ? side : tabs)
  })

  it('marks only the current destination', async () => {
    const { findAllLinks } = await mountShell(width, '/pantry')
    const current = findAllLinks().filter((a) => a.getAttribute('aria-current') === 'page')
    expect(current.map((a) => a.textContent?.trim())).toEqual(['Pantry'])
  })

  it('keeps Recipes marked on a recipe page', async () => {
    const { findAllLinks } = await mountShell(width, '/recipes/any-recipe')
    expect(findAllLinks()[1]!.getAttribute('aria-current')).toBe('page')
  })

  it('marks Cookbooks in the side bar, and Recipes in the bottom bar, on a cookbook page', async () => {
    const { findAllLinks } = await mountShell(width, '/cookbooks/any-cookbook')
    const current = findAllLinks().filter((a) => a.getAttribute('aria-current') === 'page')
    expect(current.map((a) => a.textContent?.trim())).toEqual([width >= 1024 ? 'Cookbooks' : 'Recipes'])
  })

  it('changes the main content when a destination is activated', async () => {
    const { findAllLinks, main, router } = await mountShell(width)
    expect(main().querySelector('h1')?.textContent).toBe('Recipes')
    const plan = findAllLinks().find((a) => a.textContent?.trim() === 'Plan')!
    plan.click()
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/plan'))
    await flushPromises()
    expect(main().querySelector('h1')?.textContent).toMatch(/^Plan, /)
    expect(plan.getAttribute('aria-current')).toBe('page')
    expect(findAllLinks()[0]!.hasAttribute('aria-current')).toBe(false)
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

  it('marks Plan as the current tab on a phone under menus', async () => {
    const { nav } = await mountShell(390, '/menus')
    expect(nav()!.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('Plan')
  })
})
