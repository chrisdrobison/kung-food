import type { PantryAmount, PantryStockUpdate, PantryUseRowDetail, StockState } from '@/api'
import { toAmountDraft, formatAmountText, parseAmount, unitChoices } from './pantryAmount'

/** One row of "What is left?" as the member has it: the state chosen and the text typed in the amount field. */
export interface PantryUseDraft {
  row: PantryUseRowDetail
  state: StockState
  text: string
}

/** Decimal text for a fraction whose denominator divides a power of ten, else the fraction as `toAmountDraft` writes it. */
export function formatAmountFieldText(amount: PantryAmount | null | undefined): string {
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
  if (rest !== 1n) return toAmountDraft(amount).text
  const places = Math.max(twos, fives)
  n = (n * 10n ** BigInt(places)) / d
  const digits = n.toString().padStart(places + 1, '0')
  const whole = digits.slice(0, digits.length - places)
  const fraction = digits.slice(digits.length - places).replace(/0+$/, '')
  return fraction ? `${whole}.${fraction}` : whole
}

/** A stock the member can type an amount for: one that has an exact amount now. */
export const hasField = (row: PantryUseRowDetail) => row.before.amount != null

const formatProposedText = (row: PantryUseRowDetail) => formatAmountFieldText(row.after.amount ?? row.before.amount)

export const startDraft = (row: PantryUseRowDetail): PantryUseDraft => ({ row, state: row.after.state, text: formatProposedText(row) })

/** Choosing a state; coming back from out puts the proposed amount in the field again. */
export const chooseState = (draft: PantryUseDraft, state: StockState): PantryUseDraft => ({
  ...draft,
  state,
  text: draft.state === 'Out' && state !== 'Out' ? formatProposedText(draft.row) : draft.text,
})

export const showsField = (draft: PantryUseDraft) => hasField(draft.row) && draft.state !== 'Out'

const getUnit = (row: PantryUseRowDetail) => row.before.amount?.unit ?? ''

/** The unit's text that follows the field; empty for a count. */
export const getUnitLabel = (row: PantryUseRowDetail) => unitChoices.find((choice) => choice.value === getUnit(row))?.label.replace(/^No unit$/, '') ?? ''

/** Null when the text in a visible field cannot be read. */
function parseDraftAmount(draft: PantryUseDraft): PantryAmount | undefined | null {
  if (!showsField(draft)) return undefined
  return parseAmount(draft.text, getUnit(draft.row))
}

export const isUnreadable = (draft: PantryUseDraft) => parseDraftAmount(draft) === null

function isSameAmount(a: PantryAmount | null | undefined, b: PantryAmount | null | undefined) {
  if (!a?.quantity || !b?.quantity) return !a?.quantity && !b?.quantity
  return (a.unit ?? '') === (b.unit ?? '') && BigInt(a.quantity.numerator) * BigInt(b.quantity.denominator) === BigInt(b.quantity.numerator) * BigInt(a.quantity.denominator)
}

const getDraftUseBy = (draft: PantryUseDraft) => (draft.state === 'Out' ? undefined : (draft.row.before.useBy ?? undefined))

/** Whether the row would change the pantry. A row whose amount cannot be read counts, so pressing Update can say why it does not send. */
export function doesRowDiffer(draft: PantryUseDraft): boolean {
  const amount = parseDraftAmount(draft)
  if (amount === null) return true
  const before = draft.row.before
  return draft.state !== before.state || !isSameAmount(amount, before.amount) || getDraftUseBy(draft) !== (before.useBy ?? undefined)
}

/** What to send for a row. Out sends no amount and no day. */
export function buildStockUpdate(draft: PantryUseDraft): PantryStockUpdate {
  const amount = parseDraftAmount(draft)
  const useBy = getDraftUseBy(draft)
  return { stockId: draft.row.stockId, state: draft.state, ...(amount ? { amount } : {}), ...(useBy ? { useBy } : {}) }
}

/** What undoes a row: the state, amount and day it had. */
export function buildUndoStockUpdate(row: PantryUseRowDetail): PantryStockUpdate {
  const { state, amount, useBy } = row.before
  return { stockId: row.stockId, state, ...(amount ? { amount } : {}), ...(useBy ? { useBy } : {}) }
}

/** The muted line under a food: where it is, and when something was used, what it had and used. */
export function formatDetailLine(row: PantryUseRowDetail): string {
  if (!row.used) return row.locationName
  const used = `${row.estimate ? 'about ' : ''}${formatAmountText(row.used)}`
  return `${row.locationName} · Had ${formatAmountText(row.before.amount)}, used ${used}`
}
