import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppTabs from './AppTabs.vue'

const items = [
  { label: 'Ingredients', value: 'ingredients' },
  { label: 'Method', value: 'method' },
  { label: 'Notes', value: 'notes' },
]

function mountTabs(initial = 'ingredients') {
  const model = ref(initial)
  const wrapper = mountApp(() =>
    h(
      AppTabs,
      { items, modelValue: model.value, 'onUpdate:modelValue': (v: string | undefined) => (model.value = v ?? '') },
      { default: ({ item }: { item: { label: string } }) => h('p', `${item.label} content`) },
    ),
  )
  const findAllTabs = () => [...wrapper.root.querySelectorAll<HTMLElement>('[role="tab"]')]
  return { model, findAllTabs, wrapper }
}

const press = async (el: Element, key: string) => {
  el.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
  await new Promise((resolve) => setTimeout(resolve))
}

describe('AppTabs', () => {
  it('exposes a tab list with one tab per item and marks the selected one', () => {
    const { findAllTabs, wrapper } = mountTabs()
    expect(wrapper.root.querySelector('[role="tablist"]')).not.toBeNull()
    expect(findAllTabs().map((t) => t.textContent?.trim())).toEqual(['Ingredients', 'Method', 'Notes'])
    expect(findAllTabs().map((t) => t.getAttribute('aria-selected'))).toEqual(['true', 'false', 'false'])
  })

  it('shows the selected tab panel, labelled by its tab', () => {
    const { findAllTabs, wrapper } = mountTabs('method')
    const panel = wrapper.root.querySelector('[role="tabpanel"][data-state="active"]')!
    expect(panel.textContent).toContain('Method content')
    expect(panel.getAttribute('aria-labelledby')).toBe(findAllTabs()[1]!.id)
  })

  it('moves the selection with the arrow keys', async () => {
    const { findAllTabs, model } = mountTabs()
    await flushPromises()
    findAllTabs()[0]!.focus()
    await press(findAllTabs()[0]!, 'ArrowRight')
    expect(model.value).toBe('method')
    await press(findAllTabs()[1]!, 'ArrowRight')
    expect(model.value).toBe('notes')
    await press(findAllTabs()[2]!, 'ArrowLeft')
    expect(model.value).toBe('method')
  })

  it('selects a tab when it is clicked', () => {
    const { findAllTabs, model } = mountTabs()
    findAllTabs()[2]!.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true }))
    expect(model.value).toBe('notes')
  })
})
