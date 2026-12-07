import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { parseScale } from '@/features/recipe/recipeView'
import { sampleRecipe } from '@/features/recipe/sampleRecipe'
import AppShell from '@/layout/AppShell.vue'
import { routes } from '@/router'
import { stubContainerWidth } from '@/test/containerWidth'
import { fixtureRowFor } from '@/test/kitchenFixtures'
import { mountApp } from '@/test/mountApp'
import { stubViewport } from '@/test/viewport'
import type { UnitSystem } from '@/kitchen'

async function openAt(path: string, windowWidth: number, contentWidth: number) {
  stubViewport(windowWidth)
  stubContainerWidth(contentWidth)
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(path)
  const wrapper = mountApp(() => h(AppShell), { plugins: [createPinia(), router] })
  await flushPromises()
  return { wrapper, router }
}

const openRecipe = async (windowWidth: number, contentWidth: number) =>
  (await openAt(`/recipes/${sampleRecipe.id}`, windowWidth, contentWidth)).wrapper

type Mounted = Awaited<ReturnType<typeof openRecipe>>

const choose = async (wrapper: Mounted, group: string, label: string) => {
  const radio = [...wrapper.root.querySelectorAll<HTMLElement>(`[role="radiogroup"][aria-label="${group}"] [role="radio"]`)].find(
    (r) => r.closest('label')?.textContent?.trim() === label,
  )
  radio!.click()
  await flushPromises()
}

const amounts = (wrapper: Mounted) =>
  [...wrapper.root.querySelectorAll('[data-ingredient]')].map((li) => li.querySelector('[data-amount]')!.textContent!.trim())

const ingredientNames = sampleRecipe.groups.flatMap((g) => g.ingredients.map((i) => i.name))

function expectedFromFixtures(scale: string, view: UnitSystem) {
  return sampleRecipe.groups.flatMap((g) =>
    g.ingredients.map(
      ({ quantity, names }) => fixtureRowFor(quantity, names, parseScale(scale), view)?.expect.text ?? null,
    ),
  )
}

beforeEach(() => localStorage.clear())

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('opening a recipe', () => {
  it('on a 1360 px window shows ingredients, method and context side by side', async () => {
    const wrapper = await openRecipe(1360, 1120)
    const headings = [...wrapper.root.querySelectorAll('main h2')].map((h) => h.textContent?.trim())
    expect(headings).toEqual(['Ingredients', 'Method', 'Context'])
    expect(wrapper.root.querySelector('main [role="tablist"]')).toBeNull()
  })

  it('on a 390 px window shows ingredients, method and notes as tabs, with the bottom bar visible', async () => {
    const wrapper = await openRecipe(390, 390)
    const tabs = [...wrapper.root.querySelectorAll('main [role="tab"]')].map((t) => t.textContent?.trim())
    expect(tabs).toEqual(['Ingredients', 'Method', 'Notes'])
    const links = [...wrapper.root.querySelectorAll('[data-shell="phone"] nav a')].map((a) => a.textContent?.trim())
    expect(links).toEqual(['Recipes', 'Plan', 'Pantry', 'List'])
  })

  it('shows the ingredient groups, the method and a scale and a units control', async () => {
    const wrapper = await openRecipe(1360, 1120)
    expect([...wrapper.root.querySelectorAll('main h3')].map((h) => h.textContent?.trim())).toEqual(
      sampleRecipe.groups.map((g) => g.title),
    )
    expect(wrapper.root.querySelectorAll('main ol li').length).toBe(sampleRecipe.method.length)
    expect(wrapper.root.querySelector('[role="radiogroup"][aria-label="Scale"]')).not.toBeNull()
    expect(wrapper.root.querySelector('[role="radiogroup"][aria-label="Units"]')).not.toBeNull()
  })

  it('says so when there is no such recipe', async () => {
    const { wrapper } = await openAt('/recipes/nope', 1360, 1120)
    expect(wrapper.root.querySelector('main h1')?.textContent).toBe('Recipe not found')
  })
})

describe('the recipes list', () => {
  it('links to the sample recipe', async () => {
    const { wrapper, router } = await openAt('/recipes', 1360, 1120)
    const link = [...wrapper.root.querySelectorAll<HTMLAnchorElement>('main a')].find((a) =>
      a.textContent?.includes(sampleRecipe.title),
    )
    link!.click()
    await flushPromises()
    expect(router.currentRoute.value.path).toBe(`/recipes/${sampleRecipe.id}`)
  })
})

describe('scaling and units', () => {
  it('shows the fixture text for every ingredient at 2x in the US view', async () => {
    const wrapper = await openRecipe(1360, 1120)
    await choose(wrapper, 'Scale', '2×')
    expect(amounts(wrapper)).toEqual(expectedFromFixtures('2', 'us'))
    expect(amounts(wrapper)).not.toContain(null)
  })

  it('shows the fixture text at 2x in the metric view where a fixture row covers the ingredient', async () => {
    const wrapper = await openRecipe(1360, 1120)
    await choose(wrapper, 'Scale', '2×')
    await choose(wrapper, 'Units', 'Metric')
    const shown = amounts(wrapper)
    const expected = expectedFromFixtures('2', 'metric')
    expect(expected.filter((e) => e !== null).length).toBeGreaterThanOrEqual(3)
    expected.forEach((text, i) => text !== null && expect(shown[i], ingredientNames[i]).toBe(text))
    expect(shown.join(' ')).toContain('mL')
    expect(shown.join(' ')).toContain('g')
  })

  it('shows the fixture text at half scale in the US view', async () => {
    const wrapper = await openRecipe(1360, 1120)
    await choose(wrapper, 'Scale', '½×')
    const shown = amounts(wrapper)
    expectedFromFixtures('1/2', 'us').forEach((text, i) => text !== null && expect(shown[i], ingredientNames[i]).toBe(text))
    expect(shown[0]).toBe('½ cup')
  })

  it('returns to the starting amounts at 1x', async () => {
    const wrapper = await openRecipe(1360, 1120)
    const before = amounts(wrapper)
    await choose(wrapper, 'Scale', '3×')
    expect(amounts(wrapper)).not.toEqual(before)
    await choose(wrapper, 'Scale', '1×')
    expect(amounts(wrapper)).toEqual(before)
  })

  it('opens at the scale and units last chosen for this recipe', async () => {
    const first = await openRecipe(1360, 1120)
    await choose(first, 'Scale', '3×')
    await choose(first, 'Units', 'Metric')
    const chosen = amounts(first)
    first.unmount()
    const second = await openRecipe(1360, 1120)
    expect(amounts(second)).toEqual(chosen)
    const checked = [...second.root.querySelectorAll('main [role="radio"][aria-checked="true"]')].map((r) =>
      r.closest('label')?.textContent?.trim(),
    )
    expect(checked).toEqual(['3×', 'Metric'])
  })
})

describe('keeping the screen on', () => {
  it('asks for a screen wake lock while the recipe is open and lets it go on leaving', async () => {
    const release = vi.fn(async () => {})
    const request = vi.fn(async () => ({ released: false, release }))
    vi.stubGlobal('navigator', { ...navigator, wakeLock: { request } })
    const { wrapper, router } = await openAt(`/recipes/${sampleRecipe.id}`, 1360, 1120)
    expect(request).toHaveBeenCalledWith('screen')
    await router.push('/recipes')
    await flushPromises()
    expect(release).toHaveBeenCalled()
    wrapper.unmount()
  })
})
