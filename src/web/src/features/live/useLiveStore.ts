import { defineStore } from 'pinia'
import { ref } from 'vue'
import { createHub, type LiveHub } from './liveHub'

export const lateAfterMs = 5000
const startDelays = [0, 2000, 5000, 10000]
const patientDelay = 15000

/**
 * The one live connection of the signed-in household. A feature asks to hear of changes to an entity and of every
 * (re)connection, after which it reads again because a notice may have been missed.
 */
export const useLiveStore = defineStore('live', () => {
  const live = ref(false)
  const late = ref(false)
  const noticeHandlers = new Map<string, Set<(version: number) => void>>()
  const connectedHandlers = new Set<() => void>()
  let hub: LiveHub | null = null
  let generation = 0
  let lateTimer: ReturnType<typeof setTimeout> | null = null

  function markLive() {
    live.value = true
    late.value = false
    if (lateTimer) clearTimeout(lateTimer)
    lateTimer = null
    for (const handler of [...connectedHandlers]) handler()
  }

  function markDown() {
    live.value = false
    if (lateTimer || late.value) return
    lateTimer = setTimeout(() => {
      lateTimer = null
      late.value = true
    }, lateAfterMs)
  }

  async function run(mine: number, resolve: () => Promise<string>) {
    for (let attempt = 0; mine === generation; attempt++) {
      let next: LiveHub | null = null
      try {
        next = createHub(await resolve())
        if (mine !== generation) return
        next.onNotice((notice) => {
          for (const handler of [...(noticeHandlers.get(notice.entity) ?? [])]) handler(notice.version)
        })
        next.onReconnecting(() => mine === generation && markDown())
        next.onReconnected(() => mine === generation && markLive())
        next.onClosed(() => {
          if (mine !== generation) return
          markDown()
          void run(mine, resolve)
        })
        await next.start()
        if (mine !== generation) {
          void next.stop()
          return
        }
        hub = next
        markLive()
        return
      } catch {
        void next?.stop().catch(() => undefined)
        await new Promise((done) => setTimeout(done, startDelays[attempt] ?? patientDelay))
      }
    }
  }

  /** Opens the connection and keeps trying until it is up; `resolve` gives the household to connect to. */
  function connect(resolve: () => Promise<string>) {
    disconnect()
    generation += 1
    markDown()
    void run(generation, resolve)
  }

  function disconnect() {
    generation += 1
    const closing = hub
    hub = null
    void closing?.stop().catch(() => undefined)
    live.value = false
    late.value = false
    if (lateTimer) clearTimeout(lateTimer)
    lateTimer = null
  }

  /** Calls `handler` with the version of every notice about `entity`. Returns how to stop. */
  function onNotice(entity: string, handler: (version: number) => void) {
    const handlers = noticeHandlers.get(entity) ?? new Set()
    handlers.add(handler)
    noticeHandlers.set(entity, handlers)
    return () => handlers.delete(handler)
  }

  /** Calls `handler` each time the connection is made or made again. Returns how to stop. */
  function onConnected(handler: () => void) {
    connectedHandlers.add(handler)
    return () => connectedHandlers.delete(handler)
  }

  return { live, late, connect, disconnect, onNotice, onConnected }
})
