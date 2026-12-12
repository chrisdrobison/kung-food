import { h, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppRadioGroup, { type RadioOption } from './AppRadioGroup.vue'

const options: RadioOption[] = [
  { label: 'Read only', value: 'a', attrs: { 'data-first': '' } },
  { label: 'Read and change', value: 'b', description: 'More.', attrs: { 'data-second': '' } },
]

function mountGroup(initial = 'a') {
  const model = ref(initial)
  const wrapper = mountApp(() =>
    h(AppRadioGroup, {
      label: 'What it may do',
      options,
      modelValue: model.value,
      'onUpdate:modelValue': (v: string | undefined) => (model.value = v ?? ''),
    }),
  )
  return { model, wrapper }
}

describe('AppRadioGroup', () => {
  it('is a named radio group with one radio per option and the option attributes on its label', () => {
    const { wrapper } = mountGroup()

    expect(wrapper.root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('What it may do')
    expect([...wrapper.root.querySelectorAll('[role="radio"]')].map((r) => r.getAttribute('aria-checked'))).toEqual(['true', 'false'])
    expect(wrapper.root.querySelector('[data-second]')?.textContent).toBe('Read and change')
    expect(wrapper.root.textContent).toContain('More.')
  })

  it('chooses an option when its label is clicked', async () => {
    const { model, wrapper } = mountGroup()

    wrapper.root.querySelector<HTMLElement>('[data-second]')!.click()
    await new Promise((resolve) => setTimeout(resolve))

    expect(model.value).toBe('b')
  })
})
