import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import AppShell from '@/layout/AppShell.vue'
import { routes } from '@/router'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountApp } from '@/test/mountApp'
import { stubViewport } from '@/test/viewport'

async function openRecipe(windowWidth: number, contentWidth: number) {
  stubViewport(windowWidth)
  stubContainerWidth(contentWidth)
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push('/recipes/layout-preview')
  const wrapper = mountApp(() => h(AppShell), { plugins: [createPinia(), router] })
  await flushPromises()
  return wrapper
}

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
})
