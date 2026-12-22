import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import AppCombobox from './AppCombobox.vue'
import { mountApp } from '@/test/mountApp'

interface Fruit {
  id: string
  name: string
}

const fruit: Fruit[] = [
  { id: 'apple', name: 'Apple' },
  { id: 'fig', name: 'Fig' },
]

let picked: string[]
let submitted: number
let mounted: { unmount: () => void } | null = null
let scrolled: Element[]

function mount(start = -1) {
  const text = ref('a')
  const open = ref(true)
  const Host = defineComponent(() => () =>
    h(
      AppCombobox<Fruit>,
      {
        label: 'Fruit',
        options: fruit,
        optionKey: (one: Fruit) => one.id,
        start,
        modelValue: text.value,
        'onUpdate:modelValue': (value: string) => (text.value = value),
        open: open.value,
        'onUpdate:open': (value: boolean) => (open.value = value),
        onPick: (one: Fruit) => picked.push(one.id),
        onSubmit: () => (submitted += 1),
      },
      { option: ({ option }: { option: Fruit }) => h('span', option.name) },
    ),
  )
  const wrapper = mountApp(() => h(Host))
  mounted = wrapper
  const input = wrapper.root.querySelector<HTMLInputElement>('input')!
  const press = async (key: string) => {
    input.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
    await Promise.resolve()
    await Promise.resolve()
  }
  const options = () => [...wrapper.root.querySelectorAll<HTMLElement>('[role="option"]')]
  const active = () => {
    const id = input.getAttribute('aria-activedescendant')
    return id ? wrapper.root.querySelector(`[id="${id}"]`)!.textContent!.trim() : null
  }
  return { input, press, options, active, text, root: wrapper.root }
}

beforeEach(() => {
  picked = []
  submitted = 0
  scrolled = []
  Element.prototype.scrollIntoView = function () {
    scrolled.push(this)
  }
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
})

describe('AppCombobox', () => {
  it('is a combobox over a listbox, with the start option active', () => {
    const box = mount(1)

    expect(box.input.getAttribute('role')).toBe('combobox')
    expect(box.input.getAttribute('aria-expanded')).toBe('true')
    expect(box.root.querySelector(`[id="${box.input.getAttribute('aria-controls')}"]`)!.getAttribute('role')).toBe('listbox')
    expect(box.options().map((o) => o.getAttribute('aria-selected'))).toEqual(['false', 'true'])
    expect(box.active()).toBe('Fig')
  })

  it('moves the active option with the arrows, round the ends, scrolls to it and picks it with Enter', async () => {
    const box = mount()
    expect(box.active()).toBeNull()

    await box.press('ArrowUp')
    await vi.waitFor(() => expect(box.active()).toBe('Fig'))
    await box.press('ArrowDown')
    await vi.waitFor(() => expect(box.active()).toBe('Apple'))
    expect(scrolled).toContain(box.options()[0])
    await box.press('Enter')

    expect(picked).toEqual(['apple'])
    expect(submitted).toBe(0)
  })

  it('submits on Enter with nothing active', async () => {
    const box = mount()

    await box.press('Enter')

    expect(submitted).toBe(1)
    expect(picked).toEqual([])
  })

  it('closes the list on Escape and opens it again on an arrow', async () => {
    const box = mount()

    await box.press('Escape')
    await vi.waitFor(() => expect(box.options()).toEqual([]))
    expect(box.input.getAttribute('aria-expanded')).toBe('false')
    await box.press('ArrowDown')

    await vi.waitFor(() => expect(box.options()).toHaveLength(2))
  })

  it('empties the text with its clear button and keeps focus in the field', async () => {
    const box = mount()

    box.root.querySelector<HTMLButtonElement>('button[aria-label="Clear the field"]')!.click()

    await vi.waitFor(() => expect(box.text.value).toBe(''))
    expect(document.activeElement).toBe(box.input)
  })
})
