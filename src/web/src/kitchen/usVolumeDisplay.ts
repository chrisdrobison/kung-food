import { type DisplayAmount, type DisplayTerm, buildDisplayAmount, buildPinchAmount } from './displayTypes'
import {
  type Rational,
  ZERO,
  add,
  compare,
  divide,
  equals,
  floor,
  multiply,
  createRational,
  ratioToString,
  sign,
  subtract,
} from './rational'
import { Cup, Tablespoon, Teaspoon, type Unit } from './units'

interface Candidate {
  readonly amount: Rational
  readonly unit: Unit
}

const createCandidateRatio = (n: bigint, d: bigint = 1n) => createRational(n, d)

const eighth = createCandidateRatio(1n, 8n)
const tablespoonTeaspoons = createCandidateRatio(3n)
const cupTeaspoons = createCandidateRatio(48n)

const teaspoonMeasures = [createCandidateRatio(1n, 8n), createCandidateRatio(1n, 4n), createCandidateRatio(1n, 2n), createCandidateRatio(3n, 4n), createCandidateRatio(1n), createCandidateRatio(3n, 2n), createCandidateRatio(2n), createCandidateRatio(5n, 2n)]
const tablespoonMeasures = [createCandidateRatio(1n), createCandidateRatio(3n, 2n), createCandidateRatio(2n), createCandidateRatio(3n)]
const compoundTablespoons = [createCandidateRatio(1n, 2n), createCandidateRatio(1n), createCandidateRatio(3n, 2n), createCandidateRatio(2n), createCandidateRatio(3n)]
const compoundTeaspoons = [createCandidateRatio(1n, 8n), createCandidateRatio(1n, 4n), createCandidateRatio(1n, 2n), createCandidateRatio(3n, 4n), createCandidateRatio(1n), createCandidateRatio(3n, 2n), createCandidateRatio(2n)]
const cupDenominators = [3n, 4n]

const sumTeaspoons = (terms: readonly Candidate[]) =>
  terms.reduce((total, t) => add(total, multiply(t.amount, divide(t.unit.toBase, Teaspoon.toBase))), ZERO)

const measureDistance = (terms: readonly Candidate[], teaspoons: Rational) => {
  const difference = subtract(sumTeaspoons(terms), teaspoons)
  return sign(difference) < 0 ? subtract(ZERO, difference) : difference
}

const rankDenominator = (d: bigint) => (d === 1n ? 0 : d === 2n ? 1 : d === 4n ? 2 : d === 3n ? 3 : d === 8n ? 4 : 5)

const calculateCost = (terms: readonly Candidate[]) => terms.reduce((total, t) => total + rankDenominator(t.amount.d), 0)

const computeLeadSize = (terms: readonly Candidate[]) => multiply(terms[0]!.amount, terms[0]!.unit.toBase)

function compareCandidates(teaspoons: Rational) {
  return (a: Candidate[], b: Candidate[]) =>
    compare(measureDistance(a, teaspoons), measureDistance(b, teaspoons)) ||
    a.length - b.length ||
    calculateCost(a) - calculateCost(b) ||
    compare(computeLeadSize(b), computeLeadSize(a))
}

/** The quarter and third cups, from a quarter cup up, either side of the teaspoons. */
function listCupsNear(teaspoons: Rational): Rational[] {
  const seen = new Set<string>()
  const cups: Rational[] = []
  for (const denominator of cupDenominators) {
    const steps = multiply(divide(teaspoons, cupTeaspoons), createCandidateRatio(denominator))
    const low = floor(steps)
    for (const step of [low, low + 1n]) {
      const amount = createCandidateRatio(step, denominator)
      if (step >= 1n && !seen.has(ratioToString(amount))) {
        seen.add(ratioToString(amount))
        cups.push(amount)
      }
    }
  }
  return cups
}

function listSingleTerms(teaspoons: Rational): Candidate[][] {
  return [
    ...teaspoonMeasures.map((amount) => [{ amount, unit: Teaspoon }]),
    ...tablespoonMeasures.map((amount) => [{ amount, unit: Tablespoon }]),
    ...listCupsNear(teaspoons).map((amount) => [{ amount, unit: Cup }]),
  ]
}

function listCompoundTerms(teaspoons: Rational): Candidate[][] {
  const result: Candidate[][] = []
  for (const second of compoundTablespoons) {
    for (const lead of listCupsNear(subtract(teaspoons, multiply(second, tablespoonTeaspoons)))) {
      result.push([
        { amount: lead, unit: Cup },
        { amount: second, unit: Tablespoon },
      ])
    }
  }
  for (const lead of [createCandidateRatio(1n), createCandidateRatio(2n), createCandidateRatio(3n)]) {
    for (const second of compoundTeaspoons) {
      result.push([
        { amount: lead, unit: Tablespoon },
        { amount: second, unit: Teaspoon },
      ])
    }
  }
  return result
}

function findNearest(candidates: Candidate[][], teaspoons: Rational, tolerance: Rational | null): Candidate[] | undefined {
  const allowed = tolerance
    ? candidates.filter((c) => compare(measureDistance(c, teaspoons), multiply(tolerance, teaspoons)) <= 0)
    : candidates
  return [...allowed].sort(compareCandidates(teaspoons))[0]
}

function roundToDisplayAmount(terms: Candidate[], teaspoons: Rational): DisplayAmount {
  const displayTerms: DisplayTerm[] = terms.map((t) => ({ amount: t.amount, unit: t.unit }))
  return buildDisplayAmount(equals(sumTeaspoons(terms), teaspoons), ...displayTerms)
}

export function displayUsVolume(teaspoons: Rational, tolerance: Rational, teaspoonsOnly = false): DisplayAmount {
  if (sign(teaspoons) === 0) {
    return buildDisplayAmount(true, { amount: ZERO, unit: Teaspoon })
  }
  const owned = listSingleTerms(teaspoons).filter((c) => !teaspoonsOnly || c[0]!.unit === Teaspoon)
  const single = findNearest(owned, teaspoons, tolerance)
  if (single) {
    return roundToDisplayAmount(single, teaspoons)
  }
  if (compare(teaspoons, eighth) < 0) {
    return buildPinchAmount()
  }
  const compound = teaspoonsOnly ? undefined : findNearest(listCompoundTerms(teaspoons), teaspoons, tolerance)
  if (compound) {
    return roundToDisplayAmount(compound, teaspoons)
  }
  if (compare(teaspoons, tablespoonTeaspoons) < 0) {
    const eighths = floor(add(multiply(teaspoons, createCandidateRatio(8n)), createCandidateRatio(1n, 2n)))
    return roundToDisplayAmount([{ amount: createCandidateRatio(eighths, 8n), unit: Teaspoon }], teaspoons)
  }
  return roundToDisplayAmount(findNearest([...listSingleTerms(teaspoons), ...listCompoundTerms(teaspoons)], teaspoons, null)!, teaspoons)
}

/** The amount is in teaspoons and under a tablespoon; the result is in teaspoons only. */
export const roundTeaspoons = (teaspoons: Rational, tolerance: Rational) => displayUsVolume(teaspoons, tolerance, true)
