import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { routes } from '@/router'
import { mountApp } from '@/test/mountApp'
import { findMoreTab, openMoreMenu } from '@/test/moreMenu'
import { stubViewport } from '@/test/viewport'
import AppShell from './AppShell.vue'

const tabs = ['Recipes', 'Tonight', 'Plan', 'Shopping', 'More']
const side = ['Recipes', 'Tonight', 'Cookbooks', 'Plan', 'Menus', 'Pantry', 'Shopping']

async function mountShell(width: number, path = '/recipes') {
  const viewport = stubViewport(width)
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(path)
  const wrapper = mountApp(() => h(AppShell), { plugins: [createPinia(), router] })
  await flushPromises()
  const nav = () => wrapper.root.querySelector<HTMLElement>('nav[aria-label="Main"]')
  const findAllDestinations = () => [...(nav()?.querySelectorAll<HTMLElement>('a, button') ?? [])]
  const main = () => wrapper.root.querySelector('main')!
  return { viewport, router, wrapper, nav, findAllDestinations, main }
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe.each([
  ['desktop', 1280],
  ['phone', 390],
])('AppShell on %s', (_name, width) => {
  it('has one navigation landmark listing its destinations in order', async () => {
    const { wrapper, findAllDestinations } = await mountShell(width)
    expect(wrapper.root.querySelectorAll('nav')).toHaveLength(1)
    expect(findAllDestinations().map((a) => a.textContent?.trim())).toEqual(width >= 1024 ? side : tabs)
  })

  it('marks only the current destination', async () => {
    const { findAllDestinations } = await mountShell(width, '/shopping')
    const current = findAllDestinations().filter((a) => a.hasAttribute('aria-current'))
    expect(current.map((a) => a.textContent?.trim())).toEqual(['Shopping'])
  })

  it('keeps Recipes marked on a recipe page', async () => {
    const { findAllDestinations } = await mountShell(width, '/recipes/any-recipe')
    const recipes = findAllDestinations().find((a) => a.textContent?.trim() === 'Recipes')!
    expect(recipes.getAttribute('aria-current')).toBe('page')
  })

  it('changes the main content when a destination is activated', async () => {
    const { findAllDestinations, main, router } = await mountShell(width)
    expect(main().querySelector('h1')?.textContent).toBe('Recipes')
    const plan = findAllDestinations().find((a) => a.textContent?.trim() === 'Plan')!
    plan.click()
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/plan'))
    await flushPromises()
    expect(main().querySelector('h1')?.textContent).toMatch(/^Plan, /)
    expect(plan.getAttribute('aria-current')).toBe('page')
    expect(findAllDestinations().filter((a) => a.hasAttribute('aria-current'))).toEqual([plan])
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

  it('marks Cookbooks in the side bar on a cookbook page', async () => {
    const { nav } = await mountShell(1280, '/cookbooks/any-cookbook')
    expect(nav()!.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('Cookbooks')
  })
})

describe('More in the bottom bar', () => {
  it('opens a menu of the other places, and choosing one goes there', async () => {
    const { wrapper, router, main } = await mountShell(390)
    const entries = await openMoreMenu(wrapper.root)
    expect(entries.map((entry) => entry.textContent?.trim())).toEqual(['Cookbooks', 'Menus', 'Pantry', 'Account'])

    entries[2]!.click()
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/pantry'))
    await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
    await vi.waitFor(() => expect(main().querySelector('h1')?.textContent).toBe('Pantry'))
  })

  it.each([
    ['/cookbooks/any-cookbook', 'Cookbooks'],
    ['/menus', 'Menus'],
    ['/pantry', 'Pantry'],
    ['/account', 'Account'],
  ])('is the only tab marked on %s, and marks %s in its menu', async (path, label) => {
    const { wrapper, findAllDestinations } = await mountShell(390, path)
    expect(findAllDestinations().filter((a) => a.hasAttribute('aria-current'))).toEqual([findMoreTab(wrapper.root)])

    const entries = await openMoreMenu(wrapper.root)
    expect(entries.filter((entry) => entry.getAttribute('aria-current') === 'page').map((entry) => entry.textContent?.trim())).toEqual([label])
  })
})
