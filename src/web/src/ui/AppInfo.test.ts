import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppInfo from './AppInfo.vue'

let mounted: { unmount(): void } | undefined
afterEach(() => mounted?.unmount())

function mountInfo() {
  const wrapper = mountApp(() => h(AppInfo, { label: 'About access tokens', 'data-about': '' }, { default: () => h('p', 'A token is shown once.') }))
  mounted = wrapper
  const button = () => wrapper.root.querySelector<HTMLButtonElement>('button[data-info]')!
  const content = () => document.body.querySelector<HTMLElement>('[data-info-content]')
  return { button, content }
}

const press = (key: string) => document.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))

describe('AppInfo', () => {
  it('is a button named by its label that keeps the longer text off the screen until asked', () => {
    const { button, content } = mountInfo()

    expect(button().getAttribute('aria-label')).toBe('About access tokens')
    expect(button().getAttribute('type')).toBe('button')
    expect(button().getAttribute('aria-expanded')).toBe('false')
    expect(button().hasAttribute('data-about')).toBe(true)
    expect(button().className).toContain('min-h-11')
    expect(button().className).toContain('min-w-11')
    expect(content()).toBeNull()
  })

  it('opens on a click, which is what a tap and Enter or Space on a button send, and names its text for a screen reader', async () => {
    const { button, content } = mountInfo()
    button().click()
    await flushPromises()

    expect(button().getAttribute('aria-expanded')).toBe('true')
    expect(content()!.textContent).toContain('A token is shown once.')
    const dialog = content()!.closest('[role="dialog"]')!
    expect(dialog.getAttribute('aria-labelledby')).toBe(button().id)
    expect(button().getAttribute('aria-controls')).toBe(dialog.id)
  })

  it('does not open when the pointer only rests on it', async () => {
    const { button, content } = mountInfo()
    button().dispatchEvent(new PointerEvent('pointerenter', { bubbles: true }))
    button().dispatchEvent(new MouseEvent('mouseenter', { bubbles: true }))
    await flushPromises()

    expect(content()).toBeNull()
  })

  it('closes with Escape and returns focus to the button', async () => {
    const { button, content } = mountInfo()
    button().focus()
    button().click()
    await vi.waitFor(() => expect(content()).not.toBeNull())

    press('Escape')

    await vi.waitFor(() => expect(content()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(button()))
  })

  it('closes on a second click', async () => {
    const { button, content } = mountInfo()
    button().click()
    await flushPromises()
    button().click()

    await vi.waitFor(() => expect(content()).toBeNull())
  })
})
