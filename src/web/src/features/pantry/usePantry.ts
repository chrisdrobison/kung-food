import { ref } from 'vue'
import type { PantryAmount, PantryDetail, PantryPlacement, PantryStockDetail, PantryStockUpdate, StockState } from '@/api'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { useLiveStore } from '@/features/live/useLiveStore'
import { onOfflineCleared } from '@/features/offline/offlineStore'
import { isSameStock } from './pantryFoods'
import * as source from './pantrySource'

const pantry = ref<PantryDetail | null>(null)
const status = ref<'idle' | 'loading' | 'ready' | 'failed'>('idle')
const problem = ref<string | null>(null)

// The highest version a notice has told of, how many changes of ours are in flight, and whether a read is running.
let heard = 0
let changing = 0
let reading = false
let readAgain = false
let generation = 0

const getVersion = (detail: PantryDetail) => Number(detail.version)
const isBehind = () => pantry.value !== null && heard > getVersion(pantry.value)

function forgetHeld() {
  generation += 1
  pantry.value = null
  status.value = 'idle'
  problem.value = null
  heard = 0
}

onOfflineCleared(forgetHeld)
onHouseholdChanged(forgetHeld)

/** The household's pantry. Online only: every change answers with the whole pantry, which replaces what is held. */
export function usePantry() {
  const live = useLiveStore()

  /** Takes a pantry answer, ignoring one older than what is held. */
  function adopt(next: PantryDetail, replace = false) {
    if (replace || !pantry.value || getVersion(next) >= getVersion(pantry.value)) pantry.value = next
    status.value = 'ready'
  }

  async function load() {
    const mine = generation
    if (!pantry.value) status.value = 'loading'
    problem.value = null
    reading = true
    try {
      const read = await source.loadPantry()
      if (mine !== generation) return
      adopt(read, true)
    } catch (error) {
      if (mine !== generation) return
      if (!pantry.value) {
        problem.value = source.getFailureMessage(error)
        status.value = 'failed'
      }
    } finally {
      reading = false
    }
    settle()
  }

  /** Sends a change and takes its answer. Returns why it failed, without keeping that in `problem`. */
  async function attempt(run: () => Promise<PantryDetail>): Promise<string | null> {
    const mine = generation
    changing += 1
    try {
      const answer = await run()
      if (mine === generation) adopt(answer)
      return null
    } catch (error) {
      if (mine === generation && source.isGone(error)) void refresh()
      return source.getFailureMessage(error)
    } finally {
      changing -= 1
      settle()
    }
  }

  async function change(run: () => Promise<PantryDetail>): Promise<boolean> {
    const mine = generation
    problem.value = null
    const failure = await attempt(run)
    if (failure !== null && mine === generation) problem.value = failure
    return failure === null
  }

  /** Stocks a removed food again where it was, as it was. Returns why it failed. */
  async function putBack(locationId: string, removed: PantryStockDetail): Promise<string | null> {
    const mine = generation
    let added: PantryStockDetail | undefined
    const failure = await attempt(async () => {
      const item = removed.foodId ? { foodId: removed.foodId } : { name: removed.name }
      const answer = await source.stockFood(locationId, item, removed.state)
      added = answer.locations.find((location) => location.id === locationId)?.stock.find((held) => isSameStock(held, removed))
      return answer
    })
    const { amount, useBy, state } = removed
    if (failure !== null || mine !== generation || !added || !(amount || useBy)) return failure
    const stockId = added.id
    return attempt(() => source.setStocks([{ stockId, state, amount, useBy }]))
  }

  /** Takes back an add or a restock: sets the state from before, or removes what was added. Returns why it failed. */
  const revert = (stockId: string, before: StockState | undefined) =>
    attempt(() => (before ? source.setState(stockId, before) : source.removeStock(stockId)))

  /** Sets a state, answering with why when it could not. */
  const trySetState = (stockId: string, state: StockState) => attempt(() => source.setState(stockId, state))

  /** Sets a stock's state, amount and use-by date, answering with why when it could not. */
  const tryRestore = (values: PantryStockUpdate) => attempt(() => source.setStocks([values]))

  /** Sets several stocks at once, answering with why when it could not. */
  const trySetStocks = (entries: PantryStockUpdate[]) => attempt(() => source.setStocks(entries))

  /** Moves a stock, answering with why when it could not. */
  const tryMove = (stockId: string, locationId: string) => attempt(() => source.moveStock(stockId, locationId))

  /** Reads the pantry again, once, and again if a newer notice arrived meanwhile. Failing quietly leaves what is held. */
  async function refresh() {
    if (reading) {
      readAgain = true
      return
    }
    reading = true
    const mine = generation
    try {
      do {
        readAgain = false
        try {
          const read = await source.loadPantry()
          if (mine !== generation) return
          adopt(read)
        } catch {
          return
        }
      } while (readAgain && isBehind())
    } finally {
      reading = false
    }
  }

  /** Reads again only for a notice newer than the version held. */
  function settle() {
    if (changing === 0 && !reading && isBehind()) void refresh()
  }

  function catchUp() {
    if (status.value === 'ready') void refresh()
  }

  /** Keeps the pantry in step with the household's other devices while the caller lives. Returns how to stop. */
  function follow() {
    heard = 0
    const stopNotices = live.onNotice('pantry', (version) => {
      heard = Math.max(heard, version)
      if (changing > 0) return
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
    pantry,
    status,
    problem,
    load,
    follow,
    refresh,
    putBack,
    revert,
    trySetState,
    tryRestore,
    trySetStocks,
    tryMove,
    addLocation: (name: string) => change(() => source.addLocation(name)),
    reorderLocations: (locationIds: string[]) => change(() => source.reorderLocations(locationIds)),
    renameLocation: (locationId: string, name: string) => change(() => source.renameLocation(locationId, name)),
    removeLocation: (locationId: string) => change(() => source.removeLocation(locationId)),
    stockFood: (locationId: string, item: { foodId?: string; name?: string }) => change(() => source.stockFood(locationId, item)),
    stockFoods: (entries: PantryPlacement[]) => change(() => source.stockFoods(entries)),
    setState: (stockId: string, state: StockState) => change(() => source.setState(stockId, state)),
    setAmount: (stockId: string, amount: PantryAmount | null) => change(() => source.setAmount(stockId, amount)),
    setUseBy: (stockId: string, useBy: string | null) => change(() => source.setUseBy(stockId, useBy)),
    setStocks: (entries: PantryStockUpdate[]) => change(() => source.setStocks(entries)),
    linkStock: (stockId: string, foodId: string) => change(() => source.linkStock(stockId, foodId)),
    removeStock: (stockId: string) => change(() => source.removeStock(stockId)),
  }
}
