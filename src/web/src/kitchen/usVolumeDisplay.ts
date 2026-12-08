import { type DisplayAmount, type DisplayTerm, measure, pinch } from './displayTypes'
import {
  type Ratio,
  ZERO,
  add,
  compare,
  divide,
  equals,
  floor,
  multiply,
  ratio,
  ratioToString,
  sign,
  subtract,
} from './rational'
import { Cup, Tablespoon, Teaspoon, type Unit } from './units'

interface Candidate {
  readonly amount: Ratio
  readonly unit: Unit
}

const r = (n: bigint, d: bigint = 1n) => ratio(n, d)

const eighth = r(1n, 8n)
const tablespoonTeaspoons = r(3n)
const cupTeaspoons = r(48n)

const teaspoonMeasures = [r(1n, 8n), r(1n, 4n), r(1n, 2n), r(3n, 4n), r(1n), r(3n, 2n), r(2n), r(5n, 2n)]
const tablespoonMeasures = [r(1n), r(3n, 2n), r(2n), r(3n)]
const compoundTablespoons = [r(1n, 2n), r(1n), r(3n, 2n), r(2n), r(3n)]
const compoundTeaspoons = [r(1n, 8n), r(1n, 4n), r(1n, 2n), r(3n, 4n), r(1n), r(3n, 2n), r(2n)]
const cupDenominators = [3n, 4n]

const teaspoonsOf = (terms: readonly Candidate[]) =>
  terms.reduce((total, t) => add(total, multiply(t.amount, divide(t.unit.toBase, Teaspoon.toBase))), ZERO)

const distance = (terms: readonly Candidate[], teaspoons: Ratio) => {
  const difference = subtract(teaspoonsOf(terms), teaspoons)
  return sign(difference) < 0 ? subtract(ZERO, difference) : difference
}

const denominatorCost = (d: bigint) => (d === 1n ? 0 : d === 2n ? 1 : d === 4n ? 2 : d === 3n ? 3 : d === 8n ? 4 : 5)

const cost = (terms: readonly Candidate[]) => terms.reduce((total, t) => total + denominatorCost(t.amount.d), 0)

const leadSize = (terms: readonly Candidate[]) => multiply(terms[0]!.amount, terms[0]!.unit.toBase)

function compareCandidates(teaspoons: Ratio) {
  return (a: Candidate[], b: Candidate[]) =>
    compare(distance(a, teaspoons), distance(b, teaspoons)) ||
    a.length - b.length ||
    cost(a) - cost(b) ||
    compare(leadSize(b), leadSize(a))
}

// Quarter and third cups, from a quarter cup up, on either side of the given teaspoons.
function cupsNear(teaspoons: Ratio): Ratio[] {
  const seen = new Set<string>()
  const cups: Ratio[] = []
  for (const denominator of cupDenominators) {
    const steps = multiply(divide(teaspoons, cupTeaspoons), r(denominator))
    const low = floor(steps)
    for (const step of [low, low + 1n]) {
      const amount = r(step, denominator)
      if (step >= 1n && !seen.has(ratioToString(amount))) {
        seen.add(ratioToString(amount))
        cups.push(amount)
      }
    }
  }
  return cups
}

function singles(teaspoons: Ratio): Candidate[][] {
  return [
    ...teaspoonMeasures.map((amount) => [{ amount, unit: Teaspoon }]),
    ...tablespoonMeasures.map((amount) => [{ amount, unit: Tablespoon }]),
    ...cupsNear(teaspoons).map((amount) => [{ amount, unit: Cup }]),
  ]
}

function compounds(teaspoons: Ratio): Candidate[][] {
  const result: Candidate[][] = []
  for (const second of compoundTablespoons) {
    for (const lead of cupsNear(subtract(teaspoons, multiply(second, tablespoonTeaspoons)))) {
      result.push([
        { amount: lead, unit: Cup },
        { amount: second, unit: Tablespoon },
      ])
    }
  }
  for (const lead of [r(1n), r(2n), r(3n)]) {
    for (const second of compoundTeaspoons) {
      result.push([
        { amount: lead, unit: Tablespoon },
        { amount: second, unit: Teaspoon },
      ])
    }
  }
  return result
}

function nearest(candidates: Candidate[][], teaspoons: Ratio, tolerance: Ratio | null): Candidate[] | undefined {
  const allowed = tolerance
    ? candidates.filter((c) => compare(distance(c, teaspoons), multiply(tolerance, teaspoons)) <= 0)
    : candidates
  return [...allowed].sort(compareCandidates(teaspoons))[0]
}

function asAmount(terms: Candidate[], teaspoons: Ratio): DisplayAmount {
  const displayTerms: DisplayTerm[] = terms.map((t) => ({ amount: t.amount, unit: t.unit }))
  return measure(equals(teaspoonsOf(terms), teaspoons), ...displayTerms)
}

function usVolumeAmount(teaspoons: Ratio, tolerance: Ratio, teaspoonsOnly = false): DisplayAmount {
  if (sign(teaspoons) === 0) {
    return measure(true, { amount: ZERO, unit: Teaspoon })
  }
  const owned = singles(teaspoons).filter((c) => !teaspoonsOnly || c[0]!.unit === Teaspoon)
  const single = nearest(owned, teaspoons, tolerance)
  if (single) {
    return asAmount(single, teaspoons)
  }
  if (compare(teaspoons, eighth) < 0) {
    return pinch()
  }
  const compound = teaspoonsOnly ? undefined : nearest(compounds(teaspoons), teaspoons, tolerance)
  if (compound) {
    return asAmount(compound, teaspoons)
  }
  if (compare(teaspoons, tablespoonTeaspoons) < 0) {
    const eighths = floor(add(multiply(teaspoons, r(8n)), r(1n, 2n)))
    return asAmount([{ amount: r(eighths, 8n), unit: Teaspoon }], teaspoons)
  }
  return asAmount(nearest([...singles(teaspoons), ...compounds(teaspoons)], teaspoons, null)!, teaspoons)
}

/** The ends are in teaspoons. */
export const usVolumeEnd = usVolumeAmount

/** The amount is in teaspoons and under a tablespoon; the result is in teaspoons only. */
export const teaspoonsOnlyAmount = (teaspoons: Ratio, tolerance: Ratio) => usVolumeAmount(teaspoons, tolerance, true)
