import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppButton from './AppButton.vue'
import AppMenu, { type MenuItem } from './AppMenu.vue'

let mounted: { unmount(): void } | undefined
afterEach(() => mounted?.unmount())

function mountMenu(items: MenuItem[]) {
  const wrapper = mountApp(() => h(AppMenu, { label: 'More for Milk', items }))
  mounted = wrapper
  const trigger = () => wrapper.root.querySelector<HTMLButtonElement>('button[aria-label="More for Milk"]')!
  const menu = () => document.body.querySelector<HTMLElement>('[role="menu"]')
  const findAllEntries = () => [...document.body.querySelectorAll<HTMLElement>('[role="menuitem"]')]
  return { trigger, menu, findAllEntries }
}

const pressKey = (target: Element, name: string) =>
  target.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }))

async function openByKeyboard(trigger: HTMLElement) {
  trigger.focus()
  pressKey(trigger, 'Enter')
  await flushPromises()
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())
}

describe('AppMenu', () => {
  it('is a button named by its label that keeps the items off the screen until opened', async () => {
    const { trigger, menu, findAllEntries } = mountMenu([{ label: 'Edit' }])

    expect(trigger().getAttribute('aria-haspopup')).toBe('menu')
    expect(menu()).toBeNull()

    await openByKeyboard(trigger())

    expect(findAllEntries().map((e) => e.textContent?.trim())).toEqual(['Edit'])
  })

  it('lists the destructive items last, after the others, whatever order they are given in', async () => {
    const { trigger, findAllEntries } = mountMenu([{ label: 'Delete', danger: true }, { label: 'Edit' }, { label: 'Move' }])

    await openByKeyboard(trigger())

    expect(findAllEntries().map((e) => e.textContent?.trim())).toEqual(['Edit', 'Move', 'Delete'])
    expect(document.body.querySelector('[role="separator"]')).not.toBeNull()
  })

  it('draws a line above an item that starts a group', async () => {
    const { trigger } = mountMenu([{ label: '1×' }, { label: 'Scale to your pan', startsGroup: true }])

    await openByKeyboard(trigger())

    const line = document.body.querySelector('[role="menu"] [role="separator"]')!
    const pan = [...document.body.querySelectorAll('[role="menuitem"]')].find((e) => e.textContent?.includes('pan'))!
    expect(line.compareDocumentPosition(pan) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('moves with the arrow keys, chooses with Enter and closes', async () => {
    const onSelect = vi.fn()
    const other = vi.fn()
    const { trigger, menu } = mountMenu([
      { label: 'Edit', onSelect: other },
      { label: 'Move', onSelect },
    ])
    await openByKeyboard(trigger())

    const menuEl = menu()!
    await vi.waitFor(() => expect(menuEl.contains(document.activeElement)).toBe(true))
    pressKey(document.activeElement!, 'ArrowDown')
    await flushPromises()
    const focused = document.activeElement as HTMLElement
    pressKey(focused, 'Enter')
    await flushPromises()

    expect(other).not.toHaveBeenCalled()
    await vi.waitFor(() => expect(onSelect).toHaveBeenCalledTimes(1))
    await vi.waitFor(() => expect(menu()).toBeNull())
  })

  it('closes with Escape and returns focus to its button', async () => {
    const { trigger, menu } = mountMenu([{ label: 'Edit' }])
    await openByKeyboard(trigger())

    pressKey(document.activeElement ?? document.body, 'Escape')

    await vi.waitFor(() => expect(menu()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger()))
  })

  it('does nothing when a disabled item is chosen', async () => {
    const onSelect = vi.fn()
    const { trigger, findAllEntries } = mountMenu([{ label: 'Edit', disabled: true, onSelect }])
    await openByKeyboard(trigger())

    findAllEntries()[0]!.click()
    await flushPromises()

    expect(onSelect).not.toHaveBeenCalled()
  })

  it('opens from a trigger given in its place, and still returns focus to it', async () => {
    const wrapper = mountApp(() =>
      h(AppMenu, { label: 'Add a recipe', items: [{ label: 'Write it' }] }, { trigger: () => h(AppButton, { label: 'Add', 'aria-label': 'Add a recipe' }) }),
    )
    mounted = wrapper
    const trigger = wrapper.root.querySelector<HTMLButtonElement>('button[aria-label="Add a recipe"]')!
    expect(trigger.getAttribute('aria-haspopup')).toBe('menu')
    expect(wrapper.root.querySelectorAll('button')).toHaveLength(1)

    await openByKeyboard(trigger)
    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())).toEqual(['Write it'])
    pressKey(document.activeElement ?? document.body, 'Escape')

    await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger))
  })
})

describe('AppMenu choosing an item', () => {
  it('runs the item after the menu has closed and focus is back on the button', async () => {
    const seen: (Element | null)[] = []
    const { trigger, menu } = mountMenu([{ label: 'Move', onSelect: () => seen.push(document.activeElement) }])
    await openByKeyboard(trigger())
    await vi.waitFor(() => expect(menu()!.contains(document.activeElement)).toBe(true))
    ;(document.querySelector('[role="menuitem"]') as HTMLElement).click()

    await vi.waitFor(() => expect(seen).toHaveLength(1))
    expect(menu()).toBeNull()
    expect(seen[0]).toBe(trigger())
  })

  it('lets the chosen item move focus elsewhere and keeps it there', async () => {
    const elsewhere = document.createElement('button')
    document.body.append(elsewhere)
    const { trigger, menu } = mountMenu([{ label: 'Go', onSelect: () => elsewhere.focus() }])
    await openByKeyboard(trigger())
    await vi.waitFor(() => expect(menu()!.contains(document.activeElement)).toBe(true))
    ;(document.querySelector('[role="menuitem"]') as HTMLElement).click()

    await vi.waitFor(() => expect(document.activeElement).toBe(elsewhere))
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(document.activeElement).toBe(elsewhere)
    elsewhere.remove()
  })

  it('passes data attributes and download to the item', async () => {
    const { trigger } = mountMenu([{ label: 'Save', to: '/file', external: true, download: true, data: { 'data-save': '' } }])
    await openByKeyboard(trigger())

    const item = document.querySelector('[role="menuitem"]')!
    expect(item.hasAttribute('data-save')).toBe(true)
    expect(item.hasAttribute('download')).toBe(true)
    expect(item.getAttribute('href')).toBe('/file')
  })
})

describe('AppMenu items that are checked or not', () => {
  const findAllEntriesOfAnyKind = () => [...document.body.querySelectorAll<HTMLElement>('[role^="menuitem"]')]

  it('draws them as menu item checkboxes that say which is on', async () => {
    const { trigger } = mountMenu([
      { label: 'Have', checked: true },
      { label: 'Low', checked: false },
      { label: 'Move' },
    ])

    await openByKeyboard(trigger())

    const [have, low, move] = findAllEntriesOfAnyKind()
    expect(have!.getAttribute('role')).toBe('menuitemcheckbox')
    expect(have!.getAttribute('aria-checked')).toBe('true')
    expect(low!.getAttribute('role')).toBe('menuitemcheckbox')
    expect(low!.getAttribute('aria-checked')).toBe('false')
    expect(move!.getAttribute('role')).toBe('menuitem')
  })

  it('runs an unchecked one after the menu has closed and focus is back, and does nothing for the checked one', async () => {
    const seen: (Element | null)[] = []
    const same = vi.fn()
    const { trigger, menu } = mountMenu([
      { label: 'Have', checked: true, onSelect: same },
      { label: 'Low', checked: false, onSelect: () => seen.push(document.activeElement) },
    ])
    await openByKeyboard(trigger())

    findAllEntriesOfAnyKind()[0]!.click()
    await vi.waitFor(() => expect(menu()).toBeNull())
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(same).not.toHaveBeenCalled()

    await openByKeyboard(trigger())
    const low = findAllEntriesOfAnyKind()[1]!
    low.click()

    await vi.waitFor(() => expect(seen).toHaveLength(1))
    expect(menu()).toBeNull()
    expect(seen[0]).toBe(trigger())
  })
})
