import { ApiProblem, type PantryBarcodeLookupDetail } from '@/api'
import { getFailureMessage } from './pantrySource'

export interface ScanFood {
  id: string
  name: string
}

export type ScanResult =
  | { kind: 'food'; food: ScanFood; stockedIn: string | null; productName: string | null }
  | { kind: 'unmatched'; productName: string; message: string }
  | { kind: 'unknown'; message: string }

export const scanHint = 'Hold the barcode inside the frame.'
export const scanInfo = "A quick way to add a packet to your pantry. The barcode is looked up in your household's earlier scans, then in Open Food Facts, a public food database. You confirm before anything is added."
export const noProductFound = 'No product found for this barcode.'

export function toScanResult(lookup: PantryBarcodeLookupDetail): ScanResult {
  if (lookup.food) {
    return { kind: 'food', food: { id: lookup.food.foodId, name: lookup.food.name }, stockedIn: lookup.food.stockedIn ?? null, productName: lookup.productName }
  }
  if (lookup.source === 'openFoodFacts' && lookup.productName) {
    return { kind: 'unmatched', productName: lookup.productName, message: `Open Food Facts calls it “${lookup.productName}”. Choose the food it is.` }
  }
  return { kind: 'unknown', message: noProductFound }
}

/** What to say when a lookup is refused, and whether the member can still choose the food themselves. */
export function describeLookupFailure(error: unknown): { message: string; canChoose: boolean } {
  const unavailable = error instanceof ApiProblem && error.type === 'urn:kungfood:problem:barcode-lookup-unavailable'
  return { message: getFailureMessage(error), canChoose: unavailable }
}

export const formatScanToast = (food: string, location: string) => `${food} is in ${location}.`
