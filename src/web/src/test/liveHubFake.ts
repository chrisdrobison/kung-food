import type { LiveHub, LiveNotice } from '@/features/live/liveHub'

export const noticeMethod = 'changed'
export const buildLivePath = (householdId: string) => `/api/households/${householdId}/live`

/** A stand-in for the household's connection that a test drives by hand. */
export class FakeHub implements LiveHub {
  notices: Array<(notice: LiveNotice) => void> = []
  reconnectings: Array<() => void> = []
  reconnecteds: Array<() => void> = []
  closeds: Array<() => void> = []
  stopped = false

  constructor(
    readonly householdId: string,
    private readonly outcome: { failures: number },
  ) {}

  async start() {
    if (this.outcome.failures > 0) {
      this.outcome.failures -= 1
      throw new Error('cannot connect')
    }
  }

  async stop() {
    this.stopped = true
  }

  onNotice(handler: (notice: LiveNotice) => void) {
    this.notices.push(handler)
  }
  onReconnecting(handler: () => void) {
    this.reconnectings.push(handler)
  }
  onReconnected(handler: () => void) {
    this.reconnecteds.push(handler)
  }
  onClosed(handler: () => void) {
    this.closeds.push(handler)
  }

  emit(notice: LiveNotice) {
    for (const handler of this.notices) handler(notice)
  }
  dropAndRecover() {
    for (const handler of this.reconnectings) handler()
    for (const handler of this.reconnecteds) handler()
  }
  drop() {
    for (const handler of this.reconnectings) handler()
  }
  recover() {
    for (const handler of this.reconnecteds) handler()
  }
}

export const hubs: FakeHub[] = []
export const outcome = { failures: 0 }

export function createHub(householdId: string): LiveHub {
  const hub = new FakeHub(householdId, outcome)
  hubs.push(hub)
  return hub
}

export function resetHubs() {
  hubs.length = 0
  outcome.failures = 0
}
