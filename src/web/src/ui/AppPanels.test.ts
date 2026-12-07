import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountApp } from '@/test/mountApp'
import AppPanels from './AppPanels.vue'

const panels = [
  { value: 'ingredients', label: 'Ingredients' },
  { value: 'method', label: 'Method' },
  { value: 'notes', label: 'Notes', columnLabel: 'Context' },
]

function mountPanels(width: number) {
  const container = stubContainerWidth(width)
  const wrapper = mountApp(() =>
    h(
      AppPanels,
      { panels, minWidth: 900 },
      {
        ingredients: () => h('p', 'Ingredients body'),
        method: () => h('p', 'Method body'),
        notes: () => h('p', 'Notes body'),
      },
    ),
  )
  return { container, wrapper }
}

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('AppPanels', () => {
  it('shows every panel side by side, each under its own heading, when its container is wide', async () => {
    const { wrapper } = mountPanels(1100)
    await flushPromises()
    expect(wrapper.root.querySelector('[role="tablist"]')).toBeNull()
    const headings = [...wrapper.root.querySelectorAll('h2')].map((h) => h.textContent?.trim())
    expect(headings).toEqual(['Ingredients', 'Method', 'Context'])
    const text = wrapper.root.textContent
    expect(text).toContain('Ingredients body')
    expect(text).toContain('Method body')
    expect(text).toContain('Notes body')
  })

  it('turns the panels into tabs when its container is narrow, showing the first', async () => {
    const { wrapper } = mountPanels(390)
    await flushPromises()
    const tabs = [...wrapper.root.querySelectorAll('[role="tab"]')]
    expect(tabs.map((t) => t.textContent?.trim())).toEqual(['Ingredients', 'Method', 'Notes'])
    expect(wrapper.root.querySelector('[role="tabpanel"][data-state="active"]')?.textContent).toContain(
      'Ingredients body',
    )
  })

  it('follows its container as it is resized', async () => {
    const { wrapper, container } = mountPanels(390)
    await flushPromises()
    expect(wrapper.root.querySelector('[role="tablist"]')).not.toBeNull()
    container.resize(1100)
    await flushPromises()
    expect(wrapper.root.querySelector('[role="tablist"]')).toBeNull()
    expect(wrapper.root.querySelectorAll('h2')).toHaveLength(3)
    container.resize(500)
    await flushPromises()
    expect(wrapper.root.querySelector('[role="tablist"]')).not.toBeNull()
  })
})
