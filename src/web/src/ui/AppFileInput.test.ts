import { h, ref } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppFileInput from './AppFileInput.vue'

const makeFile = (name: string, size: number) => {
  const made = new File(['x'], name)
  Object.defineProperty(made, 'size', { value: size })
  return made
}

function mountInput(props: Record<string, unknown> = {}) {
  const model = ref<File | null>(null)
  const wrapper = mountApp(() =>
    h(AppFileInput, {
      label: 'Recipe file',
      accept: '.pdf,.docx',
      ...props,
      modelValue: model.value,
      'onUpdate:modelValue': (v: File | null) => (model.value = v),
    }),
  )
  const input = () => wrapper.root.querySelector('input')!
  const choose = (chosen: File | null) => {
    Object.defineProperty(input(), 'files', {
      value: chosen ? [chosen] : [],
      configurable: true,
    })
    input().dispatchEvent(new Event('change', { bubbles: true }))
  }
  return { model, wrapper, input, choose }
}

describe('AppFileInput', () => {
  it('is a file input named by its visible label, with the accept list', () => {
    const { wrapper, input } = mountInput()
    const label = wrapper.root.querySelector('label')!
    expect(input().type).toBe('file')
    expect(label.textContent).toBe('Recipe file')
    expect(label.getAttribute('for')).toBe(input().id)
    expect(input().getAttribute('accept')).toBe('.pdf,.docx')
  })

  it('describes the input with its hint and its error and marks it invalid', () => {
    const { wrapper, input } = mountInput({
      hint: 'Up to 10 MB',
      error: 'Choose a file.',
    })
    const texts = input()
      .getAttribute('aria-describedby')!
      .split(' ')
      .map((id) => wrapper.root.querySelector(`[id="${id}"]`)?.textContent)
    expect(texts).toEqual(['Up to 10 MB', 'Choose a file.'])
    expect(input().getAttribute('aria-invalid')).toBe('true')
  })

  it('has no description and is not invalid without a hint or error', () => {
    const { input } = mountInput()
    expect(input().getAttribute('aria-describedby')).toBeNull()
    expect(input().getAttribute('aria-invalid')).toBeNull()
  })

  it('emits the chosen file and shows its name and size', async () => {
    const { wrapper, choose, model } = mountInput()
    const chosen = makeFile('stew.pdf', 2.3 * 1024 * 1024)
    choose(chosen)
    await wrapper.vm.$nextTick()
    expect(model.value).toBe(chosen)
    expect(wrapper.root.querySelector('[data-file-chosen]')!.textContent).toBe('stew.pdf, 2.3 MB')
  })

  it.each([
    [340 * 1024, '340 KB'],
    [900, '900 bytes'],
  ])('shows a size of %i bytes as %s', async (size, words) => {
    const { wrapper, choose } = mountInput()
    choose(makeFile('a.docx', size))
    await wrapper.vm.$nextTick()
    expect(wrapper.root.querySelector('[data-file-chosen]')!.textContent).toBe(`a.docx, ${words}`)
  })

  it('emits null and shows nothing when the choice is cleared', async () => {
    const { wrapper, choose, model } = mountInput()
    choose(makeFile('a.pdf', 10))
    await wrapper.vm.$nextTick()
    choose(null)
    await wrapper.vm.$nextTick()
    expect(model.value).toBeNull()
    expect(wrapper.root.querySelector('[data-file-chosen]')).toBeNull()
  })

  it('in a row is an outlined label, and leaves the chosen file’s name to the row', () => {
    const { wrapper, choose } = mountInput({ compact: true, inRow: true })
    choose(makeFile('archive.zip', 2048))

    expect(wrapper.root.querySelector('label')!.className).toContain('ring')
    return vi.waitFor(() => expect(wrapper.root.querySelector('[data-file-chosen]')).toBeNull())
  })
})
