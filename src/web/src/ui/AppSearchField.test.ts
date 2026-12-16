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

  it('offers a clear button that announces itself, once there is text', () => {
    const { wrapper, events } = field('lentl')
    const button = wrapper.root.querySelector<HTMLButtonElement>('button')!
    expect(button.getAttribute('aria-label')).toBe('Clear the search box')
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

  it('can hide its label while a screen reader still has it, and show a placeholder', () => {
    const wrapper = mountApp(() => h(AppSearchField, { label: 'Search recipes', hideLabel: true, placeholder: 'Search recipes', modelValue: '' }))
    const label = wrapper.root.querySelector('label')!
    expect(label.className).toContain('sr-only')
    expect(label.getAttribute('for')).toBe(wrapper.root.querySelector('input')!.id)
    expect(wrapper.root.querySelector('input')!.placeholder).toBe('Search recipes')
  })
})
