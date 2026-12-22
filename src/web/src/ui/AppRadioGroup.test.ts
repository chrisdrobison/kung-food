import { h, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppRadioGroup from './AppRadioGroup.vue'

const options = [
  { label: 'No section', value: 'none' },
  { label: 'Soups', value: 'soups' },
]

function mountGroup(initial = 'none') {
  const model = ref(initial)
  const wrapper = mountApp(() =>
    h(AppRadioGroup, {
      label: 'Section',
      options,
      modelValue: model.value,
      'onUpdate:modelValue': (v: string | undefined) => (model.value = v ?? ''),
    }),
  )
  const findAllRadios = () => [...wrapper.root.querySelectorAll<HTMLElement>('[role="radio"]')]
  return { model, findAllRadios, wrapper }
}

describe('AppRadioGroup', () => {
  it('is a named radio group with one radio per option, the current one checked', () => {
    const { findAllRadios, wrapper } = mountGroup('soups')
    expect(wrapper.root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('Section')
    expect(findAllRadios().map((r) => r.closest('label')?.textContent?.trim())).toEqual(['No section', 'Soups'])
    expect(findAllRadios().map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true'])
  })

  it('selects an option when it is clicked', () => {
    const { findAllRadios, model } = mountGroup()
    findAllRadios()[1]!.click()
    expect(model.value).toBe('soups')
  })
})
