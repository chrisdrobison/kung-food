import { h } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppSelect from './AppSelect.vue'
import AppTextarea from './AppTextarea.vue'

const options = [
  { label: 'No unit', value: '' },
  { label: 'cup', value: 'cup' },
]

describe('AppSelect', () => {
  it('names the select by its label and reports the chosen value', () => {
    let chosen = ''
    const wrapper = mountApp(() =>
      h(AppSelect, { label: 'Unit', options, modelValue: '', 'onUpdate:modelValue': (v: string) => (chosen = v) }),
    )
    const select = wrapper.root.querySelector('select')!
    expect(wrapper.root.querySelector('label')?.getAttribute('for')).toBe(select.id)
    select.value = 'cup'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    expect(chosen).toBe('cup')
  })

  it('keeps the label as the name but draws no text when the label is hidden', () => {
    const wrapper = mountApp(() => h(AppSelect, { label: 'Switch household', hideLabel: true, options }))
    const label = wrapper.root.querySelector('label')!
    expect(label.classList.contains('sr-only')).toBe(true)
    expect(label.getAttribute('for')).toBe(wrapper.root.querySelector('select')!.id)
  })

  it('marks the select invalid and describes it with the error', () => {
    const wrapper = mountApp(() => h(AppSelect, { label: 'Unit', options, error: 'Needs a quantity.' }))
    const select = wrapper.root.querySelector('select')!
    expect(select.getAttribute('aria-invalid')).toBe('true')
    expect(document.getElementById(select.getAttribute('aria-describedby')!)?.textContent).toBe('Needs a quantity.')
  })
})

describe('AppTextarea', () => {
  it('names the textarea by its label and marks it invalid with an error', () => {
    const wrapper = mountApp(() => h(AppTextarea, { label: 'Step 1', error: 'Enter the step.' }))
    const area = wrapper.root.querySelector('textarea')!
    expect(wrapper.root.querySelector('label')?.getAttribute('for')).toBe(area.id)
    expect(area.getAttribute('aria-invalid')).toBe('true')
    expect(wrapper.root.textContent).toContain('Enter the step.')
  })
})
