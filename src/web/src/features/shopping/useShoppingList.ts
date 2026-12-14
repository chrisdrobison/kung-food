import { ref } from 'vue'
import type { ShoppingListDetail } from '@/api'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useLiveStore } from '@/features/live/useLiveStore'
import { onOfflineCleared } from '@/features/offline/offlineStore'
import { readCopy, readQueue, writeCopy, writeQueue } from './shoppingDevice'
import { applyChange, applyQueue, enqueue, labelOf, newItemId, type Change, type Queued } from './shoppingQueue'
import * as source from './shoppingSource'

export interface DroppedChange {
  label: string
  reason: string
}

const list = ref<ShoppingListDetail | null>(null)
const status = ref<'idle' | 'loading' | 'ready' | 'failed'>('idle')
const problem = ref<string | null>(null)
const fromDevice = ref(false)
const syncedAt = ref<string | null>(null)
const waiting = ref(0)
const sent = ref(false)
const dropped = ref<DroppedChange[]>([])

// The highest version a notice has told of, how many changes of ours are in flight, and whether a read is running.
let heard = 0
let changing = 0
let reading = false
let readAgain = false

// What the device keeps for the household in use, how many times it was cleared, and the replay that is running.
let queue: Queued[] = []
let seqs = 0
let hydrated: string | null = null
let generation = 0
let replaying: Promise<boolean> | null = null
let askedAgain = false
let sending: number | null = null
let sentTimer: ReturnType<typeof setTimeout> | null = null

const sentShownMs = 6000

const versionOf = (detail: ShoppingListDetail) => Number(detail.version)
const behind = () => list.value !== null && heard > versionOf(list.value)
const offlineNow = () => typeof navigator !== 'undefined' && navigator.onLine === false

function forgetHeld() {
  generation += 1
  list.value = null
  status.value = 'idle'
  problem.value = null
  fromDevice.value = false
  syncedAt.value = null
  waiting.value = 0
  sent.value = false
  dropped.value = []
  queue = []
  hydrated = null
  heard = 0
}

onOfflineCleared(forgetHeld)
onHouseholdChanged(forgetHeld)

function showWaiting() {
  waiting.value = queue.length
}

function keepQueue() {
  showWaiting()
  if (hydrated) void writeQueue(hydrated, queue)
}

function keepCopy() {
  // IndexedDB cannot clone the reactive wrapper around the list, so a plain copy is made.
  if (hydrated && list.value && syncedAt.value)
    void writeCopy(hydrated, { list: JSON.parse(JSON.stringify(list.value)), syncedAt: syncedAt.value })
}

function flashSent() {
  sent.value = true
  if (sentTimer) clearTimeout(sentTimer)
  sentTimer = setTimeout(() => (sent.value = false), sentShownMs)
}

/** Loads what the device kept for the household: the queue, and the list when none is held. Null when no household is known. */
async function hydrate(): Promise<string | null> {
  const mine = generation
  const householdId = await useHouseholdStore().known()
  if (!householdId) return null
  if (hydrated === householdId) return householdId
  const [copy, saved] = await Promise.all([readCopy(householdId), readQueue(householdId)])
  if (mine !== generation) return null
  if (hydrated === householdId) return householdId
  hydrated = householdId
  queue = saved ?? []
  seqs = queue.reduce((most, entry) => Math.max(most, entry.seq), seqs)
  showWaiting()
  if (copy && !list.value) {
    list.value = applyQueue(copy.list, queue)
    syncedAt.value = copy.syncedAt
  }
  return householdId
}

/** The household's shopping list, shared by the page and by the dialog on a recipe. Every change answers with the whole list. */
export function useShoppingList() {
  const live = useLiveStore()

  // A read that answers after a newer one must not put the older list back; waiting changes stay on top of what the server says.
  function adopt(next: ShoppingListDetail, replace = false) {
    const shown = queue.length > 0 ? applyQueue(next, queue) : next
    if (replace || !list.value || versionOf(next) >= versionOf(list.value)) list.value = shown
    syncedAt.value = new Date().toISOString()
    fromDevice.value = false
    status.value = 'ready'
    keepCopy()
  }

  async function load() {
    const mine = generation
    if (!list.value) status.value = 'loading'
    problem.value = null
    await hydrate()
    if (mine !== generation) return
    if (offlineNow()) {
      fromDevice.value = list.value !== null
      status.value = list.value ? 'ready' : 'idle'
      return
    }
    const done = queue.length > 0 ? await replay() : false
    if (!done) {
      try {
        const read = await source.loadShoppingList()
        if (mine !== generation) return
        adopt(read, true)
      } catch (error) {
        if (mine !== generation) return
        if (list.value && source.mayRetry(error)) {
          fromDevice.value = true
          status.value = 'ready'
        } else {
          problem.value = source.failureMessage(error)
          status.value = 'failed'
        }
      }
    }
    settle()
  }

  // A change made by the server that is not a refusal of ours: the next read says how the list stands.
  async function change(run: () => Promise<ShoppingListDetail>): Promise<boolean> {
    const mine = generation
    problem.value = null
    changing += 1
    try {
      const answer = await run()
      if (mine === generation) adopt(answer)
      return true
    } catch (error) {
      if (mine === generation) problem.value = source.failureMessage(error)
      return false
    } finally {
      changing -= 1
      settle()
    }
  }

  // A change the device can keep: it shows at once, goes to the server now when it can and waits in the queue when it cannot.
  async function keep(made: Change, send: () => Promise<ShoppingListDetail>): Promise<boolean> {
    const mine = generation
    problem.value = null
    changing += 1
    try {
      const before = list.value
      if (!before) return false
      list.value = applyChange(before, made)
      const shown = list.value
      await hydrate()
      if (mine !== generation) return false

      const wait = () => {
        queue = enqueue(queue, made, labelOf(made, before), ++seqs, sending)
        keepQueue()
        keepCopy()
      }
      if (offlineNow() || queue.length > 0 || replaying) {
        wait()
        void replay()
        return true
      }
      try {
        const answer = await send()
        if (mine === generation) adopt(answer)
        return true
      } catch (error) {
        if (mine !== generation) return false
        if (source.mayRetry(error)) {
          wait()
          return true
        }
        if (source.isGone(error) && made.kind !== 'add') {
          list.value = applyChange(list.value ?? shown, {
            kind: 'delete',
            itemId: made.itemId,
          })
          void refresh()
          return true
        }
        problem.value = source.failureMessage(error)
        if (list.value === shown) list.value = before
        return false
      }
    } finally {
      changing -= 1
      settle()
    }
  }

  function send(entry: Change) {
    if (entry.kind === 'check') return source.setChecked(entry.itemId, entry.checked)
    if (entry.kind === 'delete') return source.removeItem(entry.itemId)
    return source.addByHand(entry.text, entry.itemId)
  }

  /**
   * Sends the queue in order, one change at a time, then reads the list once. A change the server answers 404 for counts as sent; another
   * refusal drops it and names it; no answer, or a failing server, stops here and keeps the rest. Resolves true when the list was read.
   */
  function replay(): Promise<boolean> {
    if (replaying) {
      askedAgain = true
      return replaying
    }
    if (offlineNow() || queue.length === 0 || !hydrated) return Promise.resolve(false)
    askedAgain = false
    const running = locked(sendAll)
      .catch(() => false)
      .then((done) => {
        replaying = null
        if ((done || askedAgain) && queue.length > 0) void replay()
        settle()
        return done
      })
    replaying = running
    return running
  }

  // Two tabs of the app must not send the same queue at once.
  function locked(work: () => Promise<boolean>): Promise<boolean> {
    const locks = typeof navigator === 'undefined' ? undefined : navigator.locks
    if (!locks) return work()
    return locks.request('kung-food-shopping-replay', { ifAvailable: true }, (held) => (held ? work() : Promise.resolve(false)))
  }

  async function sendAll(): Promise<boolean> {
    const mine = generation
    const householdId = hydrated!
    const sendingTo = await useHouseholdStore().resolve()
    if (mine !== generation || sendingTo !== householdId) return false
    const kept = await readQueue(householdId)
    if (mine !== generation) return false
    if (kept) queue = kept
    let sentSome = false
    while (queue.length > 0) {
      const head = queue[0]!
      sending = head.seq
      try {
        await send(head)
        sentSome = true
      } catch (error) {
        sending = null
        if (mine !== generation) return false
        if (source.mayRetry(error)) return false
        if (!source.isGone(error)) dropped.value = [...dropped.value, { label: head.label, reason: source.failureMessage(error) }]
      }
      sending = null
      if (mine !== generation) return false
      queue = queue.filter((entry) => entry.seq !== head.seq)
      keepQueue()
    }
    reading = true
    try {
      const read = await source.loadShoppingList()
      if (mine !== generation) return false
      adopt(read, true)
    } catch {
      return false
    } finally {
      reading = false
    }
    if (sentSome) flashSent()
    return true
  }

  async function setChecked(itemId: string, checked: boolean): Promise<boolean> {
    return keep({ kind: 'check', itemId, checked }, () => source.setChecked(itemId, checked))
  }

  async function addByHand(text: string): Promise<boolean> {
    const itemId = newItemId()
    const typed = text.trim()
    return keep({ kind: 'add', itemId, text: typed }, () => source.addByHand(typed, itemId))
  }

  async function removeItem(itemId: string): Promise<boolean> {
    return keep({ kind: 'delete', itemId }, () => source.removeItem(itemId))
  }

  /** Reads the list again, once, and again if a newer notice arrived meanwhile. Failing quietly leaves what is held. */
  async function refresh() {
    if (reading || replaying) {
      readAgain = true
      return
    }
    reading = true
    const mine = generation
    try {
      do {
        readAgain = false
        try {
          const read = await source.loadShoppingList()
          if (mine !== generation) return
          adopt(read)
        } catch {
          return
        }
      } while (readAgain && behind())
    } finally {
      reading = false
    }
  }

  // A notice for a version we already hold, our own change's echo included, is not worth a read.
  function settle() {
    if (changing === 0 && !reading && !replaying && behind()) void refresh()
  }

  // Sends what is waiting, or reads the list when nothing is.
  function catchUp() {
    if (offlineNow()) return
    if (queue.length > 0) void replay()
    else if (status.value === 'ready') void refresh()
  }

  /** Keeps the list in step with the household's other devices while the caller lives. Returns how to stop. */
  function follow() {
    heard = 0
    const stopNotices = live.onNotice('shopping-list', (version) => {
      heard = Math.max(heard, version)
      if (changing > 0 || replaying) return
      if (reading) readAgain = true
      else settle()
    })
    const stopConnected = live.onConnected(catchUp)
    window.addEventListener('online', catchUp)
    return () => {
      stopNotices()
      stopConnected()
      window.removeEventListener('online', catchUp)
    }
  }

  return {
    list,
    status,
    problem,
    fromDevice,
    syncedAt,
    waiting,
    sent,
    dropped,
    forgetDropped: () => (dropped.value = []),
    load,
    follow,
    refresh,
    putRecipe: (recipeId: string, scale: Parameters<typeof source.putRecipeOnList>[1], leftOut: string[]) =>
      change(() => source.putRecipeOnList(recipeId, scale, leftOut)),
    addByHand,
    setChecked,
    removeItem,
    removeRecipe: (recipeId: string) => change(() => source.takeRecipeOffList(recipeId)),
    clearChecked: () => change(() => source.clearChecked()),
  }
}
