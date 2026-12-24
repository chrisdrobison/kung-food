import { afterEach, describe, expect, it, vi } from 'vitest'
import { createApp, h } from 'vue'
import AppChoiceButtons from './AppChoiceButtons.vue'

let unmount: (() => void) | null = null
afterEach(() => unmount?.())

function mount(chosen: (value?: string) => void) {
  const root = document.body.appendChild(document.createElement('div'))
  const app = createApp({
    render: () =>
      h(AppChoiceButtons, {
        label: 'Kept in',
        modelValue: 'b',
        options: [
          { label: 'Fridge', value: 'a' },
          { label: 'Freezer', value: 'b' },
          { label: 'Cupboard', value: 'c', disabled: true },
          { label: 'Shelf', value: 'd' },
        ],
        'onUpdate:modelValue': chosen,
      }),
  })
  app.mount(root)
  unmount = () => (app.unmount(), root.remove())
  return [...root.querySelectorAll<HTMLButtonElement>('[role="radio"]')]
}

const press = (on: Element, key: string) => on.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))

describe('AppChoiceButtons', () => {
  it('marks the chosen one, stops Tab at it, and tells of a press on another only', () => {
    const chosen = vi.fn()
    const [fridge, freezer, cupboard, shelf] = mount(chosen)

    expect([fridge, freezer, cupboard, shelf].map((button) => [button!.getAttribute('aria-checked'), button!.tabIndex, button!.disabled])).toEqual([
      ['false', -1, false],
      ['true', 0, false],
      ['false', -1, true],
      ['false', -1, false],
    ])
    freezer!.click()
    expect(chosen).not.toHaveBeenCalled()
    fridge!.click()
    expect(chosen).toHaveBeenCalledWith('a')
  })

  it('moves focus with the arrows, past what is off and around the ends, without choosing', () => {
    const chosen = vi.fn()
    const [fridge, freezer, , shelf] = mount(chosen)

    freezer!.focus()
    press(freezer!, 'ArrowRight')
    expect(document.activeElement).toBe(shelf)
    press(shelf!, 'ArrowDown')
    expect(document.activeElement).toBe(fridge)
    press(fridge!, 'ArrowLeft')
    expect(document.activeElement).toBe(shelf)
    expect(chosen).not.toHaveBeenCalled()
  })
})
