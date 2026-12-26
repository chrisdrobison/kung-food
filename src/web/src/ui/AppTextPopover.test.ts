import { h } from 'vue'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppTextPopover from './AppTextPopover.vue'

let mounted: { unmount(): void } | undefined
afterEach(() => mounted?.unmount())

describe('AppTextPopover', () => {
  it('is a button of the words that shows its content on a click and takes focus back on Escape', async () => {
    const wrapper = mountApp(() => h(AppTextPopover, { 'data-words': '' }, { default: () => 'olive oil', content: () => h('p', '2 tbsp') }))
    mounted = wrapper
    const button = wrapper.root.querySelector<HTMLButtonElement>('button[data-words]')!
    const content = () => document.body.querySelector<HTMLElement>('[data-text-popover-content]')
    expect(button.getAttribute('type')).toBe('button')
    expect(button.textContent).toBe('olive oil')
    expect(content()).toBeNull()

    button.focus()
    button.click()
    await vi.waitFor(() => expect(content()!.textContent).toBe('2 tbsp'))
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(content()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(button))
  })
})
