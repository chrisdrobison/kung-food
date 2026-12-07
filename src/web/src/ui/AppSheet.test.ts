import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppButton from './AppButton.vue'
import AppSheet from './AppSheet.vue'

function mountSheet() {
  const open = ref(false)
  const wrapper = mountApp(() => [
    h(AppButton, { label: 'Open sheet', onClick: () => (open.value = true) }),
    h(
      AppSheet,
      { title: 'Scale this recipe', open: open.value, 'onUpdate:open': (v: boolean) => (open.value = v) },
      { default: () => h('button', { type: 'button' }, 'Inside') },
    ),
  ])
  const opener = () => wrapper.root.querySelector<HTMLButtonElement>('button')!
  const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  return { open, opener, dialog }
}

const pressEscape = () =>
  document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

describe('AppSheet', () => {
  it('shows nothing until it is opened', () => {
    expect(mountSheet().dialog()).toBeNull()
  })

  it('opens as a dialog named by its title and shows its content', async () => {
    const { opener, dialog } = mountSheet()
    opener().click()
    await flushPromises()
    expect(dialog()).not.toBeNull()
    const titleId = dialog()!.getAttribute('aria-labelledby')!
    expect(document.getElementById(titleId)?.textContent).toBe('Scale this recipe')
    expect(dialog()!.textContent).toContain('Inside')
  })

  it('has a close button that closes it', async () => {
    const { opener, dialog, open } = mountSheet()
    opener().click()
    await flushPromises()
    const close = dialog()!.querySelector<HTMLButtonElement>('button[aria-label]')!
    close.click()
    await flushPromises()
    expect(open.value).toBe(false)
  })

  it('moves focus into itself when opened', async () => {
    const { opener, dialog } = mountSheet()
    opener().focus()
    opener().click()
    await vi.waitFor(() => expect(dialog()?.contains(document.activeElement)).toBe(true))
  })

  it('closes with Escape and returns focus to the element that opened it', async () => {
    const { opener, dialog, open } = mountSheet()
    opener().focus()
    opener().click()
    await vi.waitFor(() => expect(dialog()?.contains(document.activeElement)).toBe(true))
    pressEscape()
    await vi.waitFor(() => expect(open.value).toBe(false))
    await vi.waitFor(() => expect(document.activeElement).toBe(opener()))
  })
})
