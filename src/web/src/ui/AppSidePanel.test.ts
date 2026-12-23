import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import { stubViewport } from '@/test/viewport'
import AppButton from './AppButton.vue'
import AppSidePanel from './AppSidePanel.vue'
import { useAppToast } from './useAppToast'

let mounted: { unmount: () => void } | null = null

afterEach(() => {
  mounted?.unmount()
  mounted = null
  vi.unstubAllGlobals()
})

function mountPanel(props: { beside?: boolean; description?: string } = {}, width = 1360) {
  const viewport = stubViewport(width)
  const open = ref(false)
  const shown = ref(true)
  let toast!: ReturnType<typeof useAppToast>
  const wrapper = mountApp(() => [
    h({ setup: () => ((toast = useAppToast()), () => null) }),
    h(AppButton, { label: 'Open panel', onClick: () => (open.value = true) }),
    h('input', { 'aria-label': 'On the page' }),
    shown.value
      ? h(
          AppSidePanel,
          { title: 'Scale this recipe', ...props, open: open.value, 'onUpdate:open': (v: boolean) => (open.value = v) },
          {
            default: () => h('input', { 'aria-label': 'Inside' }),
            actions: () => h('button', { type: 'button' }, 'Act'),
            foot: () => h('button', { type: 'button' }, 'At the foot'),
          },
        )
      : null,
  ])
  mounted = wrapper
  const opener = () => wrapper.root.querySelector<HTMLButtonElement>('button')!
  const onPage = () => wrapper.root.querySelector<HTMLInputElement>('[aria-label="On the page"]')!
  const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const inside = () => dialog()!.querySelector<HTMLInputElement>('[aria-label="Inside"]')!
  const close = () => dialog()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!
  async function openPanel() {
    opener().focus()
    opener().click()
    await vi.waitFor(() => expect(dialog()?.contains(document.activeElement)).toBe(true))
    // Reka starts to listen for presses outside one task later.
    await new Promise((done) => setTimeout(done))
  }
  return { open, shown, viewport, offerUndo: (words: string, undo: () => void) => toast.offerUndo(words, undo), opener, onPage, dialog, inside, close, openPanel }
}

async function press(element: Element) {
  element.dispatchEvent(new Event('pointerdown', { bubbles: true }))
  ;(element as HTMLElement).focus()
  element.dispatchEvent(new Event('pointerup', { bubbles: true }))
  ;(element as HTMLElement).click()
  await flushPromises()
}

const pressEscape = () =>
  document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

const readRootProperty = (name: string) => document.documentElement.style.getPropertyValue(name)

describe('AppSidePanel', () => {
  it('shows nothing until it is opened', () => {
    expect(mountPanel().dialog()).toBeNull()
  })

  it('opens as a dialog named by its title, with its description, actions, content and foot', async () => {
    const { dialog, openPanel } = mountPanel({ description: 'For tonight.' })
    await openPanel()
    const titleId = dialog()!.getAttribute('aria-labelledby')!
    expect(document.getElementById(titleId)?.textContent?.trim()).toBe('Scale this recipe')
    const descriptionId = dialog()!.getAttribute('aria-describedby')!
    expect(document.getElementById(descriptionId)?.textContent?.trim()).toBe('For tonight.')
    expect([...dialog()!.querySelectorAll('button, input')].map((part) => part.getAttribute('aria-label') ?? part.textContent?.trim())).toEqual([
      'Act',
      'Close',
      'Inside',
      'At the foot',
    ])
  })

  it('has a close button that closes it and returns focus to what opened it', async () => {
    const { opener, open, close, openPanel } = mountPanel()
    await openPanel()
    close().click()
    await vi.waitFor(() => expect(open.value).toBe(false))
    await vi.waitFor(() => expect(document.activeElement).toBe(opener()))
  })

  it('closes with Escape and returns focus to what opened it', async () => {
    const { opener, open, openPanel } = mountPanel()
    await openPanel()
    pressEscape()
    await vi.waitFor(() => expect(open.value).toBe(false))
    await vi.waitFor(() => expect(document.activeElement).toBe(opener()))
  })

  it.each([
    ['lying over the page', {}, 1360],
    ['made to stand beside a window too narrow for it', { beside: true }, 1279],
  ])('closes on a press on the page when %s', async (_, props, width) => {
    const { open, openPanel } = mountPanel(props, width)
    await openPanel()
    await press(document.body)
    await vi.waitFor(() => expect(open.value).toBe(false))
  })

  describe('beside the page', () => {
    it('stays open while the page is pressed and used', async () => {
      const { open, onPage, openPanel } = mountPanel({ beside: true })
      await openPanel()
      await press(onPage())
      expect(document.activeElement).toBe(onPage())
      expect(open.value).toBe(true)
    })

    it('leaves focus where the member moved it on the page', async () => {
      const { open, onPage, dialog, openPanel } = mountPanel({ beside: true })
      await openPanel()
      await press(onPage())
      pressEscape()
      await vi.waitFor(() => expect(open.value).toBe(false))
      await vi.waitFor(() => expect(dialog()).toBeNull())
      await new Promise((done) => setTimeout(done, 20))
      expect(document.activeElement).toBe(onPage())
    })

    it('lets Tab leave its last control for the page', async () => {
      const { dialog, openPanel } = mountPanel({ beside: true })
      await openPanel()
      const last = [...dialog()!.querySelectorAll('button')].at(-1)!
      last.focus()
      expect(last.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }))).toBe(true)
    })

    it('returns focus to what opened it when focus is on nothing', async () => {
      const { opener, open, openPanel } = mountPanel({ beside: true })
      await openPanel()
      ;(document.activeElement as HTMLElement).blur()
      pressEscape()
      await vi.waitFor(() => expect(open.value).toBe(false))
      await vi.waitFor(() => expect(document.activeElement).toBe(opener()))
    })

    it('asks the page for room, and gives it back when it closes', async () => {
      const { close, openPanel } = mountPanel({ beside: true })
      await openPanel()
      expect(readRootProperty('--kf-panel-room')).toBe('22rem')
      expect(readRootProperty('--kf-panel-width')).toBe('22rem')
      close().click()
      await flushPromises()
      expect(readRootProperty('--kf-panel-room')).toBe('')
      expect(readRootProperty('--kf-panel-width')).toBe('')
    })

    it('gives the room back when it leaves the page while open', async () => {
      const { shown, openPanel } = mountPanel({ beside: true })
      await openPanel()
      shown.value = false
      await flushPromises()
      expect(readRootProperty('--kf-panel-room')).toBe('')
      expect(readRootProperty('--kf-panel-width')).toBe('')
    })
  })

  it.each([
    ['over the page on a desktop', 1100, '27.5rem'],
    ['on a phone', 390, ''],
  ])('tells how wide it stands at the right, and asks for no room, %s', async (_, width, published) => {
    const { openPanel } = mountPanel({}, width)
    await openPanel()
    expect(readRootProperty('--kf-panel-width')).toBe(published)
    expect(readRootProperty('--kf-panel-room')).toBe('')
  })

  it.each([
    ['beside', 1360, [1100, 390, 1360]],
    ['over', 900, [1100, 1360, 390]],
  ])('keeps what was typed while the window changes width, opened %s', async (_, width, widths) => {
    const { viewport, inside, openPanel } = mountPanel({ beside: true }, width)
    await openPanel()
    const field = inside()
    field.value = 'soup'
    for (const next of widths) {
      viewport.resize(next)
      await flushPromises()
      expect(inside()).toBe(field)
      expect(field.value).toBe('soup')
    }
  })

  it.each([
    ['over the page', {}],
    ['beside it', { beside: true }],
  ])('stays open %s when a toast is pressed', async (_, props) => {
    const { open, openPanel, offerUndo } = mountPanel(props)
    await openPanel()
    const undo = vi.fn()
    offerUndo('Removed Peas.', undo)
    await vi.waitFor(() => expect(document.querySelector('[role="region"] li button')).not.toBeNull())

    await press(document.querySelector('[role="region"] li button')!)

    expect(undo).toHaveBeenCalledOnce()
    expect(open.value).toBe(true)
  })
})
