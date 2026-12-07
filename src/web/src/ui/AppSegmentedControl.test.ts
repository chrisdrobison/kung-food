import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppSegmentedControl from './AppSegmentedControl.vue'

const options = [
  { label: 'Half', value: 'half' },
  { label: 'One', value: 'one' },
  { label: 'Double', value: 'double' },
]

function mountControl(initial = 'one') {
  const model = ref(initial)
  const wrapper = mountApp(() =>
    h(AppSegmentedControl, {
      label: 'Scale',
      options,
      modelValue: model.value,
      'onUpdate:modelValue': (v: string | undefined) => (model.value = v ?? ''),
    }),
  )
  const radios = () => [...wrapper.root.querySelectorAll<HTMLElement>('[role="radio"]')]
  return { model, radios, wrapper }
}

const press = async (el: Element, key: string) => {
  el.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
  await new Promise((resolve) => setTimeout(resolve))
}

describe('AppSegmentedControl', () => {
  it('is a named radio group with one radio per option', () => {
    const { radios, wrapper } = mountControl()
    expect(wrapper.root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('Scale')
    expect(radios().map((r) => r.closest('label')?.textContent?.trim())).toEqual(['Half', 'One', 'Double'])
  })

  it('shows the current value as the checked radio', () => {
    const { radios } = mountControl('one')
    expect(radios().map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true', 'false'])
  })

  it('selects an option when it is clicked', () => {
    const { radios, model } = mountControl()
    radios()[2]!.click()
    expect(model.value).toBe('double')
  })

  it('moves the selection with the arrow keys', async () => {
    const { radios, model } = mountControl('one')
    await flushPromises()
    const current = radios()[1]!
    current.focus()
    await press(current, 'ArrowRight')
    await vi.waitFor(() => expect(model.value).toBe('double'))
    await press(radios()[2]!, 'ArrowLeft')
    await vi.waitFor(() => expect(model.value).toBe('one'))
  })
})
