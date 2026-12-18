import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppButton from './AppButton.vue'
import AppDialog from './AppDialog.vue'

function mountDialog() {
  const open = ref(false)
  const wrapper = mountApp(() => [
    h(AppButton, { label: 'Open dialog', onClick: () => (open.value = true) }),
    h(
      AppDialog,
      { title: 'Remove it?', open: open.value, 'onUpdate:open': (v: boolean) => (open.value = v) },
      {
        default: () => h('p', 'Body text'),
        actions: () => [h('button', { type: 'button' }, 'Cancel'), h('button', { type: 'button' }, 'Remove')],
      },
    ),
  ])
  const opener = () => wrapper.root.querySelector<HTMLButtonElement>('button')!
  const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  return { open, opener, dialog }
}

describe('AppDialog', () => {
  it('shows nothing until it is opened', () => {
    expect(mountDialog().dialog()).toBeNull()
  })

  it('opens as a dialog named by its title with its body and its actions, and no close button of its own', async () => {
    const { opener, dialog } = mountDialog()
    opener().click()
    await flushPromises()

    const titleId = dialog()!.getAttribute('aria-labelledby')!
    expect(document.getElementById(titleId)?.textContent).toBe('Remove it?')
    expect(dialog()!.textContent).toContain('Body text')
    expect([...dialog()!.querySelectorAll('button')].map((b) => b.textContent)).toEqual(['Cancel', 'Remove'])
  })

  it('focuses the first action when opened, so a Cancel placed first is the default', async () => {
    const { opener, dialog } = mountDialog()
    opener().click()

    await vi.waitFor(() => expect(document.activeElement).toBe(dialog()!.querySelector('button')))
  })

  it('closes with Escape and returns focus to the element that opened it', async () => {
    const { opener, dialog, open } = mountDialog()
    opener().focus()
    opener().click()
    await vi.waitFor(() => expect(dialog()?.contains(document.activeElement)).toBe(true))

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(open.value).toBe(false))
    await vi.waitFor(() => expect(document.activeElement).toBe(opener()))
  })

  it('puts focus where focusAfterClose says when it closes, instead of back on the opener', async () => {
    const open = ref(false)
    const target = document.createElement('button')
    document.body.append(target)
    const wrapper = mountApp(() => [
      h(AppButton, { label: 'Open dialog', onClick: () => (open.value = true) }),
      h(
        AppDialog,
        { title: 'Make it', open: open.value, 'onUpdate:open': (v: boolean) => (open.value = v), focusAfterClose: () => target },
        { default: () => h('p', 'Body'), actions: () => h('button', { type: 'button' }, 'Close') },
      ),
    ])
    const opener = wrapper.root.querySelector<HTMLButtonElement>('button')!
    opener.focus()
    opener.click()
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).not.toBeNull())

    open.value = false

    await vi.waitFor(() => expect(document.activeElement).toBe(target))
    target.remove()
  })

  it('draws inside the element its portal names', async () => {
    const scope = document.createElement('div')
    scope.id = 'kf-test-scope'
    document.body.append(scope)
    mountApp(() =>
      h(AppDialog, { title: 'Scoped', open: true, portal: '#kf-test-scope' }, { default: () => h('p', 'Body'), actions: () => h('button', { type: 'button' }, 'Close') }),
    )

    await vi.waitFor(() => expect(scope.querySelector('[role="dialog"]')).not.toBeNull())
    scope.remove()
  })
})
