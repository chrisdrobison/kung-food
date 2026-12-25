import type { RouterScrollBehavior } from 'vue-router'

const longestWait = 5000
const personScrolls = ['wheel', 'touchmove', 'keydown', 'pointerdown'] as const

/** Waits until the page can scroll that far down, and answers false when the person scrolls it first. */
function waitForHeight(top: number): Promise<boolean> {
  let resolve!: (reached: boolean) => void
  const promise = new Promise<boolean>((settle) => (resolve = settle))
  const canReach = () => document.documentElement.scrollHeight - window.innerHeight >= top
  const giveUpAt = Date.now() + longestWait
  const letGo = () => resolve(false)
  personScrolls.forEach((event) => window.addEventListener(event, letGo, { once: true, passive: true }))
  const look = setInterval(() => (canReach() || Date.now() >= giveUpAt) && resolve(true), 16)
  if (canReach()) resolve(true)
  return promise.finally(() => {
    clearInterval(look)
    personScrolls.forEach((event) => window.removeEventListener(event, letGo))
  })
}

/** Puts a page that is gone back to where it was left, once what it loads has made it that long. */
export const restoreScrollPosition: RouterScrollBehavior = async (_to, _from, saved) =>
  saved !== null && (await waitForHeight(saved.top)) ? saved : false
