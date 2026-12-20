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

describe('AppPanels columns, sticky and under', () => {
  const body = (value: string) => () => h('p', `${value} body`)

  function mountWith(panelList: unknown[], props: object = {}) {
    stubContainerWidth(1100)
    return mountApp(() =>
      h(AppPanels, { panels: panelList as never, minWidth: 900, ...props }, { ingredients: body('Ingredients'), method: body('Method'), notes: body('Notes'), nutrition: body('Nutrition') }),
    )
  }

  it('sets the column widths it is given', async () => {
    const wrapper = mountWith(panels, { columns: '20rem minmax(0, 1fr) minmax(0, 1fr)' })
    await flushPromises()
    expect((wrapper.root.querySelector('.grid') as HTMLElement).style.gridTemplateColumns).toBe('20rem minmax(0px, 1fr) minmax(0px, 1fr)')
  })

  it('keeps a sticky panel in view and lets it scroll by itself', async () => {
    const wrapper = mountWith([{ ...panels[0]!, sticky: true }, panels[1]])
    await flushPromises()
    const sticky = wrapper.root.querySelector('[data-panel="ingredients"]')!
    expect(sticky.className).toContain('sticky')
    expect(sticky.className).toContain('overflow-y-auto')
    expect(sticky.className).toContain('-mx-2')
    expect(sticky.className).toContain('px-2')
    expect(wrapper.root.querySelector('[data-panel="method"]')!.className).not.toContain('sticky')
  })

  it('puts an under panel in the column of the panel it names, with its own heading', async () => {
    const wrapper = mountWith([panels[0]!, panels[1]!, { value: 'notes', label: 'Notes', under: 'method' }])
    await flushPromises()
    expect(wrapper.root.querySelectorAll('.grid > section')).toHaveLength(2)
    const method = wrapper.root.querySelector('[data-panel="method"]')!
    expect(method.textContent).toContain('Notes body')
    expect([...method.querySelectorAll('h2')].map((h) => h.textContent?.trim())).toEqual(['Method', 'Notes'])
  })

  it('still gives an under panel its own tab when narrow', async () => {
    stubContainerWidth(500)
    const wrapper = mountApp(() =>
      h(AppPanels, { panels: [panels[0], panels[1], { value: 'notes', label: 'Notes', under: 'method' }] as never }, { ingredients: body('Ingredients'), method: body('Method'), notes: body('Notes') }),
    )
    await flushPromises()
    expect([...wrapper.root.querySelectorAll('[role="tab"]')].map((t) => t.textContent?.trim())).toEqual(['Ingredients', 'Method', 'Notes'])
  })

  it('shows a tab panel as a tab beside the panel it names, the first one selected, with the under panels in the first tab', async () => {
    const wrapper = mountWith([panels[0]!, panels[1]!, { value: 'notes', label: 'Notes', under: 'method' }, { value: 'nutrition', label: 'Nutrition', tab: 'method' }])
    await flushPromises()
    expect(wrapper.root.querySelectorAll('.grid > section')).toHaveLength(2)
    const method = wrapper.root.querySelector('[data-panel="method"]')!
    expect([...method.querySelectorAll('[role="tab"]')].map((t) => t.textContent?.trim())).toEqual(['Method', 'Nutrition'])
    expect([...method.querySelectorAll('h2')].map((h) => h.textContent?.trim())).toEqual(['Notes'])
    expect(method.querySelector('[role="tab"][aria-selected="true"]')?.textContent).toContain('Method')
    const active = method.querySelector('[role="tabpanel"][data-state="active"]')!
    expect(active.textContent).toContain('Method body')
    expect(active.textContent).toContain('Notes body')
    expect(active.textContent).not.toContain('Nutrition body')
  })

  it('shows the tab panel when its tab is chosen', async () => {
    const wrapper = mountWith([panels[0]!, panels[1]!, { value: 'nutrition', label: 'Nutrition', tab: 'method' }])
    await flushPromises()
    const tab = [...wrapper.root.querySelectorAll<HTMLElement>('[role="tab"]')].find((t) => t.textContent?.includes('Nutrition'))!
    tab.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, button: 0 }))
    await flushPromises()
    expect(wrapper.root.querySelector('[data-panel="method"] [role="tabpanel"][data-state="active"]')?.textContent).toContain('Nutrition body')
  })

  it('gives a tab panel its own tab when narrow', async () => {
    stubContainerWidth(500)
    const wrapper = mountApp(() =>
      h(AppPanels, { panels: [panels[0], panels[1], { value: 'nutrition', label: 'Nutrition', tab: 'method' }] as never }, { ingredients: body('Ingredients'), method: body('Method'), nutrition: body('Nutrition') }),
    )
    await flushPromises()
    expect([...wrapper.root.querySelectorAll('[role="tab"]')].map((t) => t.textContent?.trim())).toEqual(['Ingredients', 'Method', 'Nutrition'])
  })
})
