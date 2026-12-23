import { defineComponent, h, ref, type VNode } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import { expectToast, readToasts } from '@/test/toasts'
import AppDialog from './AppDialog.vue'
import { useAppToast } from './useAppToast'
import { useErrorToast } from './useErrorToast'

afterEach(() => vi.useRealTimers())

function open(page: () => VNode = () => h('main')) {
  const problem = ref<string | null>(null)
  let toast!: ReturnType<typeof useAppToast>
  const Page = defineComponent({
    setup() {
      toast = useAppToast()
      useErrorToast(problem, 'Could not save')
      return page
    },
  })
  mountApp(() => h(Page))
  return { problem, toast }
}

describe('a toast', () => {
  it('shows what was said and goes away by itself', async () => {
    const { toast } = open()
    toast.say('Copied.')
    await expectToast('Copied.')
    toast.clear()

    vi.useFakeTimers()
    toast.say('“Lentil soup” was deleted.')
    await vi.advanceTimersByTimeAsync(3000)
    expect(readToasts()).toEqual(['“Lentil soup” was deleted.'])
    await vi.advanceTimersByTimeAsync(3000)
    expect(readToasts()).toEqual([])
  })

  it('stays longer for a problem, then goes away by itself', async () => {
    const { toast, problem } = open()
    toast.say('Copied.')
    await expectToast('Copied.')
    toast.clear()

    vi.useFakeTimers()
    problem.value = 'You are offline.'
    await vi.advanceTimersByTimeAsync(6000)
    expect(readToasts()).toEqual(['Could not save You are offline.'])
    await vi.advanceTimersByTimeAsync(3000)
    expect(readToasts()).toEqual([])
  })

  it('goes when the problem is cleared, and comes back when the same thing goes wrong again', async () => {
    const { problem } = open()
    problem.value = 'You are offline.'
    await expectToast('Could not save You are offline.')

    problem.value = null
    await vi.waitFor(() => expect(readToasts()).toEqual([]))

    problem.value = 'You are offline.'
    await expectToast('Could not save You are offline.')
  })

  it('is read out, also while a dialog is open', async () => {
    const readOut = (live: string) =>
      [...document.querySelectorAll(`[aria-live="${live}"]`)].filter((region) => !region.closest('[aria-hidden="true"]')).map((region) => region.textContent!.trim())

    const { toast } = open(() => h(AppDialog, { open: true, title: 'Delete this recipe?' }))
    await vi.waitFor(() => expect(document.querySelector('[aria-hidden="true"]')).not.toBeNull())

    toast.say('Copied.')
    toast.fail('You are offline.', 'Could not save')

    await vi.waitFor(() => expect(readOut('polite')).toEqual(['Copied.']))
    expect(readOut('assertive')).toEqual(['Could not save You are offline.'])
  })
})

const findUndoButtons = () => [...document.querySelectorAll<HTMLButtonElement>('[role="region"] li button')].filter((button) => button.textContent?.trim() === 'Undo')

async function findUndo() {
  await vi.waitFor(() => expect(findUndoButtons()).toHaveLength(1))
  return findUndoButtons()[0]!
}

describe('offerUndo', () => {
  it('keeps only the last change to undo', async () => {
    const toast = open().toast
    const first = vi.fn()
    const second = vi.fn()
    toast.offerUndo('Removed Peas.', first)
    await findUndo()
    toast.offerUndo('Removed Rice.', second)
    await vi.waitFor(() => expect(readToasts()).toEqual(['Removed Rice.']))

    ;(await findUndo()).click()

    expect(first).not.toHaveBeenCalled()
    expect(second).toHaveBeenCalledOnce()
  })

  it('undoes once, then says so', async () => {
    const toast = open().toast
    const undo = vi.fn(async () => null)
    toast.offerUndo('Removed Peas.', undo)
    const button = await findUndo()

    button.click()
    button.click()
    await flushPromises()

    expect(undo).toHaveBeenCalledOnce()
    await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
  })

  it('says why when the undo is refused', async () => {
    const toast = open().toast
    toast.offerUndo('Removed Peas.', async () => 'That location is gone.')

    ;(await findUndo()).click()

    await expectToast('That location is gone.')
  })

  it('takes a waiting Undo away', async () => {
    const toast = open().toast
    const undo = vi.fn()
    toast.offerUndo('Removed Peas.', undo)
    await findUndo()

    toast.takeUndo()

    await vi.waitFor(() => expect(readToasts()).toEqual([]))
    expect(undo).not.toHaveBeenCalled()
  })
})
