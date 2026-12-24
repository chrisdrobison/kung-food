import { onScopeDispose, reactive } from 'vue'
import type { PantryStockDetail, PantryStockUpdate, StockState } from '@/api'
import { useAppToast } from '@/ui/useAppToast'
import { usePantry } from './usePantry'

const sendAfter = 600
const nextStates: Record<StockState, StockState> = { Have: 'Low', Low: 'Out', Out: 'Have' }

interface Waiting {
  name: string
  /** The stock as it was before the first tap. */
  began: PantryStockUpdate
  to: StockState
  timer?: ReturnType<typeof setTimeout>
}

/**
 * The states tapped on rows: shown at once, sent once the taps stop, and offered back with Undo. What still waits is sent when the
 * caller goes or the app is hidden.
 */
export function useStateSteps() {
  const { pantry, trySetState, tryRestore } = usePantry()
  const toast = useAppToast()
  const waiting = reactive(new Map<string, Waiting>())
  const sending = reactive(new Map<string, StockState>())
  const last = new Map<string, Promise<void>>()

  const findStock = (stockId: string) => pantry.value?.locations.flatMap((location) => location.stock).find((stock) => stock.id === stockId)

  /** The state a row shows: the one tapped, until the server has answered for it. */
  const readState = (stock: PantryStockDetail) => waiting.get(stock.id)?.to ?? sending.get(stock.id) ?? stock.state

  function readValues(stock: PantryStockDetail): PantryStockUpdate {
    const state = readState(stock)
    return { stockId: stock.id, state, amount: stock.amount ?? null, useBy: state === 'Out' ? null : (stock.useBy ?? null) }
  }

  function send(stockId: string) {
    const change = waiting.get(stockId)
    if (!change) return
    clearTimeout(change.timer)
    waiting.delete(stockId)
    if (change.to === change.began.state || !findStock(stockId)) return
    sending.set(stockId, change.to)
    const run = async () => {
      const failure = await trySetState(stockId, change.to)
      if (last.get(stockId) === mine) sending.delete(stockId)
      if (failure) toast.fail(failure)
      else toast.offerUndo(`${change.name}: ${change.to}.`, () => undo(change.began))
    }
    const before = last.get(stockId)
    const mine: Promise<void> = before ? before.then(run) : run()
    last.set(stockId, mine)
  }

  function undo(began: PantryStockUpdate) {
    clearTimeout(waiting.get(began.stockId)?.timer)
    waiting.delete(began.stockId)
    return tryRestore(began)
  }

  /** Sends every change that waits. */
  function flush() {
    for (const stockId of [...waiting.keys()]) send(stockId)
  }

  /** Holds a state for a stock, sending what waits for any other. */
  function hold(stockId: string, to: StockState): Waiting | undefined {
    for (const other of [...waiting.keys()]) if (other !== stockId) send(other)
    const stock = findStock(stockId)
    if (!stock) return
    const held = waiting.get(stockId)
    if (held) {
      clearTimeout(held.timer)
      held.to = to
    } else if (readState(stock) !== to) waiting.set(stockId, { name: stock.name, began: readValues(stock), to })
    return waiting.get(stockId)
  }

  /** A tap on a row's state: the next state, sent when the taps stop. */
  function step(stockId: string) {
    const stock = findStock(stockId)
    if (!stock) return
    const change = hold(stockId, nextStates[readState(stock)])
    if (change) change.timer = setTimeout(() => send(stockId), sendAfter)
  }

  /** A state chosen outright, sent at once. */
  function choose(stockId: string, state: StockState) {
    if (hold(stockId, state)) send(stockId)
  }

  const sendWhenHidden = () => {
    if (document.visibilityState === 'hidden') flush()
  }
  document.addEventListener('visibilitychange', sendWhenHidden)
  onScopeDispose(() => {
    document.removeEventListener('visibilitychange', sendWhenHidden)
    flush()
  })

  return { readState, step, choose, flush, findNextState: (state: StockState) => nextStates[state] }
}
