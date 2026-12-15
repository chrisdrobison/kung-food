import { h, nextTick, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppFilesInput from './AppFilesInput.vue'

function mountInput(props: Record<string, unknown> = {}) {
  const model = ref<File[]>([])
  const wrapper = mountApp(() =>
    h(AppFilesInput, { label: 'Photos', accept: 'image/*', ...props, modelValue: model.value, 'onUpdate:modelValue': (v: File[]) => (model.value = v) }),
  )
  const input = () => wrapper.root.querySelector('input')!
  const choose = (chosen: File[]) => {
    Object.defineProperty(input(), 'files', { value: chosen, configurable: true })
    input().dispatchEvent(new Event('change', { bubbles: true }))
  }
  return { model, wrapper, input, choose }
}

describe('AppFilesInput', () => {
  it('is a file input that takes several files, named by its visible label, with the accept list', () => {
    const { wrapper, input } = mountInput()
    const label = wrapper.root.querySelector('label')!
    expect(input().type).toBe('file')
    expect(input().multiple).toBe(true)
    expect(label.getAttribute('for')).toBe(input().id)
    expect(input().getAttribute('accept')).toBe('image/*')
  })

  it('puts the chosen files in the model in order and names them', async () => {
    const { model, wrapper, choose } = mountInput()
    choose([new File(['x'], 'a.jpg'), new File(['y'], 'b.png')])
    expect(model.value.map((file) => file.name)).toEqual(['a.jpg', 'b.png'])
    await nextTick()
    expect(wrapper.root.querySelector('[data-files-chosen]')?.textContent?.trim()).toBe('a.jpg, b.png')
  })

  it('marks the input invalid and shows the error', () => {
    const { wrapper, input } = mountInput({ error: 'Choose photos.' })
    expect(input().getAttribute('aria-invalid')).toBe('true')
    expect(wrapper.root.textContent).toContain('Choose photos.')
  })
})
