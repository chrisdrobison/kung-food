import { h, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppCheckboxGroup, { type CheckboxOption } from './AppCheckboxGroup.vue'

const options: CheckboxOption[] = [
  { label: 'Read only', value: 'read', fixed: true, attrs: { 'data-read': '' } },
  { label: 'Change the list', value: 'list', description: 'Adds.', attrs: { 'data-list': '' } },
  { label: 'Change the plan', value: 'plan', attrs: { 'data-plan': '' } },
]

function mountGroup(initial: string[] = ['read']) {
  const model = ref(initial)
  const wrapper = mountApp(() =>
    h(AppCheckboxGroup, {
      label: 'What it may do',
      options,
      modelValue: model.value,
      'onUpdate:modelValue': (v: string[] | undefined) => (model.value = v ?? []),
    }),
  )
  return { model, wrapper }
}

const box = (root: HTMLElement, hook: string) => root.querySelector(hook)!.closest('[data-slot="item"]')!.querySelector<HTMLElement>('[role="checkbox"]')!

describe('AppCheckboxGroup', () => {
  it('is a named group with one checkbox per option, the fixed one on and unchangeable', () => {
    const { wrapper } = mountGroup()

    const group = wrapper.root.querySelector('[aria-label="What it may do"]')
    expect(group).not.toBeNull()
    expect([...wrapper.root.querySelectorAll('[role="checkbox"]')].map((c) => c.getAttribute('aria-checked'))).toEqual(['true', 'false', 'false'])
    expect(box(wrapper.root, '[data-read]').hasAttribute('disabled') || box(wrapper.root, '[data-read]').getAttribute('data-disabled') !== null).toBe(true)
    expect(wrapper.root.textContent).toContain('Adds.')
  })

  it('toggles an option when its label is clicked and keeps the others', async () => {
    const { model, wrapper } = mountGroup()

    wrapper.root.querySelector<HTMLElement>('[data-plan]')!.click()
    await new Promise((resolve) => setTimeout(resolve))
    wrapper.root.querySelector<HTMLElement>('[data-list]')!.click()
    await new Promise((resolve) => setTimeout(resolve))

    expect(model.value.sort()).toEqual(['list', 'plan', 'read'])
  })
})
