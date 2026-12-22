import { flushPromises } from '@vue/test-utils'
import { expect, vi } from 'vitest'

/** Presses a button and waits for its work to end: the button is enabled again, or gone with its page. */
export async function pressAndWait(button: HTMLButtonElement) {
  button.click()
  await flushPromises()
  await vi.waitFor(() => expect(button.isConnected && button.disabled).toBe(false))
  await flushPromises()
}
