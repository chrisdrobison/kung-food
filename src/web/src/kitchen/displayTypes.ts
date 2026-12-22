import type { Rational } from './rational'
import type { QuantityKind } from './quantity'
import type { Unit } from './units'

export type DisplayForm = 'measure' | 'pinch'

/** `unit` is absent for a count. */
export interface DisplayTerm {
  readonly amount: Rational
  readonly unit?: Unit
}

/** At most two terms, largest first; none for a pinch. `isExact` is true when the terms add up to the scaled amount. */
export interface DisplayAmount {
  readonly form: DisplayForm
  readonly terms: readonly DisplayTerm[]
  readonly isExact: boolean
}

export interface DisplayedQuantity {
  readonly kind: QuantityKind
  readonly low: DisplayAmount | null
  readonly high: DisplayAmount | null
}

export interface CountNames {
  readonly singular: string
  readonly plural: string
}

export const buildDisplayAmount = (isExact: boolean, ...terms: DisplayTerm[]): DisplayAmount => ({
  form: 'measure',
  terms,
  isExact,
})

export const buildPinchAmount = (): DisplayAmount => ({ form: 'pinch', terms: [], isExact: false })
