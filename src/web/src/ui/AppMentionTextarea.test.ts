import { defineComponent, h, nextTick, ref } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppMentionTextarea from './AppMentionTextarea.vue'
import type { Mention, MentionOption } from './mention'

const options: MentionOption[] = [
  { id: 'eggs', label: 'eggs', detail: '2 eggs' },
  { id: 'flour', label: 'flour', detail: '1 cup flour' },
  { id: 'fennel', label: 'fennel', detail: '1 fennel bulb' },
]

function mountTextarea(initial = '') {
  const picks: [MentionOption, Mention][] = []
  const announced: string[] = []
  const Host = defineComponent({
    setup() {
      const text = ref(initial)
      return () =>
        h(AppMentionTextarea, {
          label: 'Step 1',
          options,
          modelValue: text.value,
          'onUpdate:modelValue': (value: string) => (text.value = value),
          onAnnounce: (message: string) => announced.push(message),
          onPick: (option: MentionOption, mention: Mention) => {
            picks.push([option, mention])
            text.value = text.value.slice(0, mention.start) + option.label + text.value.slice(mention.end)
          },
        })
    },
  })
  const wrapper = mountApp(() => h(Host))
  const area = wrapper.root.querySelector('textarea')!
  const type = async (text: string) => {
    area.value = text
    area.setSelectionRange(text.length, text.length)
    area.dispatchEvent(new Event('input', { bubbles: true }))
    await nextTick()
  }
  const pressKey = async (name: string, init: KeyboardEventInit = {}) => {
    const event = new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true, ...init })
    area.dispatchEvent(event)
    await nextTick()
    return event
  }
  const listed = () => [...wrapper.root.querySelectorAll('[role="option"]')].map((o) => o.querySelector('span')?.textContent)
  return { wrapper, area, type, pressKey, listed, picks, announced }
}

describe('AppMentionTextarea', () => {
  it('is a combobox that is closed until an @ is typed', async () => {
    const { area, type, wrapper } = mountTextarea()
    expect(area.getAttribute('role')).toBe('combobox')
    expect(area.getAttribute('aria-expanded')).toBe('false')
    expect(area.hasAttribute('aria-controls')).toBe(false)
    await type('Whisk the eggs')
    expect(wrapper.root.querySelector('[role="listbox"]')).toBeNull()
  })

  it('opens a listbox of the options on @ and filters it by what follows', async () => {
    const { area, type, listed, wrapper, announced } = mountTextarea()
    await type('Whisk @')
    expect(listed()).toEqual(['eggs', 'flour', 'fennel'])
    expect(area.getAttribute('aria-expanded')).toBe('true')
    const list = wrapper.root.querySelector('[role="listbox"]')!
    expect(area.getAttribute('aria-controls')).toBe(list.id)
    await type('Whisk @fl')
    expect(listed()).toEqual(['flour'])
    expect(announced.at(-1)).toContain('1 to pick')
    expect(wrapper.root.querySelector('[aria-live]:not([data-toast-live])')).toBeNull()
  })

  it('moves the active option with the arrows, wrapping, and names it for assistive technology', async () => {
    const { area, type, pressKey, wrapper } = mountTextarea()
    await type('Add @')
    const activeId = () => area.getAttribute('aria-activedescendant')
    const labelOfActive = () => document.getElementById(activeId()!)?.textContent
    expect(labelOfActive()).toContain('eggs')
    await pressKey('ArrowDown')
    expect(labelOfActive()).toContain('flour')
    await pressKey('ArrowUp')
    await pressKey('ArrowUp')
    expect(labelOfActive()).toContain('fennel')
    expect(wrapper.root.querySelector('[aria-selected="true"]')?.id).toBe(activeId())
  })

  it('picks the active option with Enter, without a line break, and reports where the @ was', async () => {
    const { type, pressKey, picks, area } = mountTextarea()
    await type('Whisk @f')
    await pressKey('ArrowDown')
    const enter = await pressKey('Enter')
    expect(enter.defaultPrevented).toBe(true)
    expect(picks).toHaveLength(1)
    expect(picks[0]![0].id).toBe('fennel')
    expect(picks[0]![1]).toEqual({ start: 6, end: 8, query: 'f' })
    await nextTick()
    expect(area.value).toBe('Whisk fennel')
    expect(area.selectionStart).toBe(12)
  })

  it('picks an option that is clicked, and keeps the focus in the text', async () => {
    const { type, wrapper, picks } = mountTextarea()
    await type('@')
    const second = wrapper.root.querySelectorAll<HTMLElement>('[role="option"]')[1]!
    const down = new MouseEvent('mousedown', { bubbles: true, cancelable: true })
    second.dispatchEvent(down)
    second.click()
    await nextTick()
    expect(down.defaultPrevented).toBe(true)
    expect(picks[0]![0].id).toBe('flour')
  })

  it('closes on Escape and leaves the typed text, and does not reopen for the same @', async () => {
    const { area, type, pressKey, listed } = mountTextarea()
    await type('Whisk @fl')
    const escape = await pressKey('Escape')
    expect(escape.defaultPrevented).toBe(true)
    expect(listed()).toEqual([])
    expect(area.value).toBe('Whisk @fl')
    await type('Whisk @flo')
    expect(listed()).toEqual([])
    await type('Whisk @flo and @')
    expect(listed()).toEqual(['eggs', 'flour', 'fennel'])
  })

  it('leaves the arrows, Enter and the move shortcut alone when nothing is open or Alt is held', async () => {
    const { type, pressKey } = mountTextarea()
    await type('Whisk')
    expect((await pressKey('Enter')).defaultPrevented).toBe(false)
    await type('Whisk @')
    expect((await pressKey('ArrowDown', { altKey: true })).defaultPrevented).toBe(false)
  })

  it('closes when the @ is followed by a space or the text has no @', async () => {
    const { type, listed } = mountTextarea()
    await type('Whisk @fl ')
    expect(listed()).toEqual([])
    await type('me@example')
    expect(listed()).toEqual([])
  })
})
