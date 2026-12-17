import type { PantryAmount, PantryStockUpdate, PantryUseRowDetail, StockState } from '@/api'
import { amountDraft, amountText, parseAmount, unitChoices } from './pantryAmount'

/** One row of "What is left?" as the member has it: the state chosen and the text typed in the amount field. */
export interface UseDraft {
  row: PantryUseRowDetail
  state: StockState
  text: string
}

/** Decimal text for a fraction whose denominator divides a power of ten, else the fraction as `amountDraft` writes it. */
export function amountFieldText(amount: PantryAmount | null | undefined): string {
  if (!amount?.quantity) return ''
  let n = BigInt(amount.quantity.numerator)
  const d = BigInt(amount.quantity.denominator)
  let rest = d
  let twos = 0
  let fives = 0
  while (rest % 2n === 0n) {
    rest /= 2n
    twos += 1
  }
  while (rest % 5n === 0n) {
    rest /= 5n
    fives += 1
  }
  if (rest !== 1n) return amountDraft(amount).text
  const places = Math.max(twos, fives)
  n = (n * 10n ** BigInt(places)) / d
  const digits = n.toString().padStart(places + 1, '0')
  const whole = digits.slice(0, digits.length - places)
  const fraction = digits.slice(digits.length - places).replace(/0+$/, '')
  return fraction ? `${whole}.${fraction}` : whole
}

/** A stock the member can type an amount for: one that has an exact amount now. */
export const hasField = (row: PantryUseRowDetail) => row.before.amount != null

const proposedText = (row: PantryUseRowDetail) => amountFieldText(row.after.amount ?? row.before.amount)

export const startDraft = (row: PantryUseRowDetail): UseDraft => ({ row, state: row.after.state, text: proposedText(row) })

/** Choosing a state; coming back from out puts the proposed amount in the field again. */
export const chooseState = (draft: UseDraft, state: StockState): UseDraft => ({
  ...draft,
  state,
  text: draft.state === 'Out' && state !== 'Out' ? proposedText(draft.row) : draft.text,
})

export const showsField = (draft: UseDraft) => hasField(draft.row) && draft.state !== 'Out'

const unitOf = (row: PantryUseRowDetail) => row.before.amount?.unit ?? ''

/** The unit's text that follows the field; empty for a count. */
export const unitLabel = (row: PantryUseRowDetail) => unitChoices.find((choice) => choice.value === unitOf(row))?.label.replace(/^No unit$/, '') ?? ''

/** Null when the text in a visible field cannot be read. */
function amountOf(draft: UseDraft): PantryAmount | undefined | null {
  if (!showsField(draft)) return undefined
  return parseAmount(draft.text, unitOf(draft.row))
}

export const unreadable = (draft: UseDraft) => amountOf(draft) === null

function sameAmount(a: PantryAmount | null | undefined, b: PantryAmount | null | undefined) {
  if (!a?.quantity || !b?.quantity) return !a?.quantity && !b?.quantity
  return (a.unit ?? '') === (b.unit ?? '') && BigInt(a.quantity.numerator) * BigInt(b.quantity.denominator) === BigInt(b.quantity.numerator) * BigInt(a.quantity.denominator)
}

const useByOf = (draft: UseDraft) => (draft.state === 'Out' ? undefined : (draft.row.before.useBy ?? undefined))

/** Whether the row would change the pantry. A row whose amount cannot be read counts, so pressing Update can say why it does not send. */
export function differs(draft: UseDraft): boolean {
  const amount = amountOf(draft)
  if (amount === null) return true
  const before = draft.row.before
  return draft.state !== before.state || !sameAmount(amount, before.amount) || useByOf(draft) !== (before.useBy ?? undefined)
}

/** What to send for a row. Out sends no amount and no day. */
export function entryOf(draft: UseDraft): PantryStockUpdate {
  const amount = amountOf(draft)
  const useBy = useByOf(draft)
  return { stockId: draft.row.stockId, state: draft.state, ...(amount ? { amount } : {}), ...(useBy ? { useBy } : {}) }
}

/** What undoes a row: the state, amount and day it had. */
export function beforeEntryOf(row: PantryUseRowDetail): PantryStockUpdate {
  const { state, amount, useBy } = row.before
  return { stockId: row.stockId, state, ...(amount ? { amount } : {}), ...(useBy ? { useBy } : {}) }
}

/** The muted line under a food: where it is, and when something was used, what it had and used. */
export function detailLine(row: PantryUseRowDetail): string {
  if (!row.used) return row.locationName
  const used = `${row.estimate ? 'about ' : ''}${amountText(row.used)}`
  return `${row.locationName} · Had ${amountText(row.before.amount)}, used ${used}`
}
