import { defineComponent, h, ref, type VNode } from 'vue'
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
