import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'

const needRefresh = ref(false)
const updateServiceWorker = vi.fn()

vi.mock('virtual:pwa-register/vue', () => ({
  useRegisterSW: () => ({ needRefresh, offlineReady: ref(false), updateServiceWorker }),
}))

const { default: UpdatePrompt } = await import('./UpdatePrompt.vue')

const findNamed = (root: HTMLElement, label: string) =>
  [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)

beforeEach(() => {
  needRefresh.value = false
  updateServiceWorker.mockReset()
})

describe('UpdatePrompt', () => {
  it('offers nothing while the installed version is current', async () => {
    const { root } = mountApp(() => h(UpdatePrompt))
    await flushPromises()
    expect(root.querySelector('[role="status"]')).toBeNull()
  })

  it('offers the update when a new version is waiting', async () => {
    const { root } = mountApp(() => h(UpdatePrompt))
    needRefresh.value = true
    await flushPromises()
    expect(root.querySelector('[role="status"]')?.textContent).toContain('new version')
    expect(findNamed(root, 'Update')).toBeDefined()
  })

  it('activates the new version and reloads when accepted', async () => {
    const { root } = mountApp(() => h(UpdatePrompt))
    needRefresh.value = true
    await flushPromises()
    findNamed(root, 'Update')!.click()
    expect(updateServiceWorker).toHaveBeenCalledWith(true)
  })

  it('goes away without updating when dismissed', async () => {
    const { root } = mountApp(() => h(UpdatePrompt))
    needRefresh.value = true
    await flushPromises()
    findNamed(root, 'Later')!.click()
    await flushPromises()
    expect(root.querySelector('[role="status"]')).toBeNull()
    expect(updateServiceWorker).not.toHaveBeenCalled()
  })
})
