import { h, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppSearchField from './AppSearchField.vue'

function field(initial = '') {
  const value = ref(initial)
  const events: string[] = []
  const wrapper = mountApp(() =>
    h(AppSearchField, {
      label: 'Search recipes',
      modelValue: value.value,
      'onUpdate:modelValue': (next: string) => (value.value = next),
      onClear: () => events.push('clear'),
      onSubmit: () => events.push('submit'),
    }),
  )
  return { wrapper, value, events, input: () => wrapper.root.querySelector('input')! }
}

describe('AppSearchField', () => {
  it('is a search input named by its visible label', () => {
    const { wrapper, input } = field()
    const label = wrapper.root.querySelector('label')!
    expect(input().type).toBe('search')
    expect(label.textContent).toContain('Search recipes')
    expect(label.getAttribute('for')).toBe(input().id)
  })

  it('has no clear button while empty', () => {
    const { wrapper } = field()
    expect(wrapper.root.querySelector('button')).toBeNull()
  })

  it('offers a clear button that is at least 44 px and announces itself, once there is text', () => {
    const { wrapper, events } = field('lentl')
    const button = wrapper.root.querySelector<HTMLButtonElement>('button')!
    expect(button.getAttribute('aria-label')).toBe('Clear the search box')
    expect(button.className).toContain('min-h-11')
    expect(button.className).toContain('min-w-11')
    button.click()
    expect(events).toEqual(['clear'])
  })

  it('says submit on Enter and passes typing through the model', async () => {
    const { value, events, input } = field()
    input().value = 'red'
    input().dispatchEvent(new Event('input', { bubbles: true }))
    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    expect(value.value).toBe('red')
    expect(events).toEqual(['submit'])
  })

  it('has a field at least 44 px tall', () => {
    const { input } = field()
    expect(input().className).toContain('min-h-11')
  })
})
