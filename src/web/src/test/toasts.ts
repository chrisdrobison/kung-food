import { expect, vi } from 'vitest'

/** What the toasts on screen say, oldest first. */
export const readToasts = () =>
  [...document.querySelectorAll('[role="region"] li')].flatMap((toast) => {
    const words = [...toast.querySelectorAll('[data-slot="title"], [data-slot="description"]')].map((part) => part.textContent!.trim())
    return words.length > 0 ? [words.join(' ')] : []
  })

/** Waits for one toast, with these words in it. */
export const expectToast = (words: string | RegExp) =>
  vi.waitFor(() => expect(readToasts()).toEqual([typeof words === 'string' ? expect.stringContaining(words) : expect.stringMatching(words)]))
