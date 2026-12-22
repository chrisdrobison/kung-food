import type { IngredientLineDetail, RecipeChangeDetail, YieldDetail } from '@/api'
import { type Quantity, type UnitSystem, STRICT_TOLERANCE, displayQuantity, createExactQuantity, findUnit, createRangeQuantity, createRational, renderDisplayed, scaleYield, formatYield } from '@/kitchen'
import { formatAmount, fromFraction } from '../editor/quantityText'
import { formatMinutes } from '../servings'

const quoteText = (text: string | null) => (text ? `“${text}”` : 'nothing')

const shortenText = (text: string) => (text.length > 80 ? `${text.slice(0, 79).trimEnd()}…` : text)

const capitaliseFirstLetter = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

const formatExactAmount = (line: IngredientLineDetail) =>
  [formatAmount({ lo: fromFraction(line.quantity!), hi: line.quantityTo ? fromFraction(line.quantityTo) : undefined }), line.unit]
    .filter(Boolean)
    .join(' ')

function toQuantity(line: IngredientLineDetail): Quantity | null {
  const unit = line.unit ? findUnit(line.unit) : undefined
  if (!line.quantity || (line.unit && !unit)) return null
  try {
    const lo = fromFraction(line.quantity)
    return line.quantityTo ? createRangeQuantity(lo, fromFraction(line.quantityTo), unit) : createExactQuantity(lo, unit)
  } catch {
    return null
  }
}

/** The line's amount as the kitchen shows it, or the exact fraction when the kitchen cannot show it; null when there is none. */
function formatChangedAmount(line: IngredientLineDetail, units: UnitSystem) {
  if (!line.quantity) return null
  const quantity = toQuantity(line)
  return quantity ? renderDisplayed(displayQuantity(quantity, units, STRICT_TOLERANCE)) : formatExactAmount(line)
}

const getFood = (line: IngredientLineDetail) => line.food ?? line.text

/** What a line is called in a sentence: its food, or its text when it has none. */
const getLineLabel = (line: IngredientLineDetail) => capitaliseFirstLetter(getFood(line))

/** "1 tsp salt": the amount, then the food or the text. A line whose text is its whole description reads as its text. */
const formatLineText = (line: IngredientLineDetail, units: UnitSystem) => {
  const amount = formatChangedAmount(line, units)
  return amount && line.food ? `${amount} ${line.food}` : line.text
}

/** A yield in words: "6 servings", "4 to 6 servings", "one 9-inch pie". The exact fractions are shown when the display would round them. */
function formatYieldWords(value: YieldDetail, exactly = false) {
  if (!value.amount) return value.unit ?? ''
  const lo = fromFraction(value.amount)
  const hi = value.amountTo ? fromFraction(value.amountTo) : undefined
  const amount = exactly ? formatAmount({ lo, hi }) : formatYield(scaleYield(lo, hi, createRational(1n)))
  return value.unit ? `${amount} ${value.unit}` : amount
}

function describeYieldChange(change: RecipeChangeDetail) {
  const before = change.previousYield
  const after = change.yield
  if (!before && after) return `Yield added: ${formatYieldWords(after)}`
  if (before && !after) return `Yield removed (was ${formatYieldWords(before)})`
  let from = formatYieldWords(before!)
  let to = formatYieldWords(after!)
  if (from === to) {
    from = formatYieldWords(before!, true)
    to = formatYieldWords(after!, true)
  }
  return `Yield changed from ${from} to ${to}`
}

const timeLabels = { PrepTimeChanged: 'Prep time', CookTimeChanged: 'Cook time', TotalTimeChanged: 'Total time' } as const

function describeTimeChange(change: RecipeChangeDetail, label: string) {
  const before = change.previousMinutes === null || change.previousMinutes === undefined ? null : Number(change.previousMinutes)
  const after = change.minutes === null || change.minutes === undefined ? null : Number(change.minutes)
  if (before === null && after !== null) return `${label} added: ${formatMinutes(after)}`
  if (before !== null && after === null) return `${label} removed (was ${formatMinutes(before)})`
  return `${label} changed from ${formatMinutes(before!)} to ${formatMinutes(after!)}`
}

const formatPrepositionPhrase = (preposition: string, name: string | null) => (name ? ` ${preposition} ${name}` : '')

const formatGroupLabel = (name: string | null) => name ?? 'the unnamed group'

function describeAmountChange(change: RecipeChangeDetail, units: UnitSystem) {
  const before = change.previousLine!
  const after = change.line!
  let from = formatChangedAmount(before, units)
  let to = formatChangedAmount(after, units)
  if (from !== null && from === to) {
    from = formatExactAmount(before)
    to = formatExactAmount(after)
  }
  return `${getLineLabel(after)}: ${from ?? 'no amount'} → ${to ?? 'no amount'}`
}

function describeSubRecipeChange(change: RecipeChangeDetail) {
  const before = change.previousLine!.subRecipe
  const line = change.line!
  if (!line.subRecipe) return `Removed the recipe link from ${getLineLabel(line)}`
  return before ? `Changed the recipe ${getLineLabel(line)} links to` : `Linked ${getLineLabel(line)} to a recipe`
}

/** One change as a sentence in recipe terms. Quantities come from the kitchen display code, never from raw numbers. */
export function describeChange(change: RecipeChangeDetail, units: UnitSystem = 'us'): string {
  const line = change.line
  const step = change.step
  switch (change.kind) {
    case 'TitleChanged':
      return `Title changed from ${quoteText(change.previousTitle)} to ${quoteText(change.title)}`
    case 'IngredientGroupAdded':
      return change.groupName ? `Added the ingredient group ${quoteText(change.groupName)}` : 'Added an ingredient group'
    case 'IngredientGroupRemoved':
      return change.groupName ? `Removed the ingredient group ${quoteText(change.groupName)}` : 'Removed an ingredient group'
    case 'IngredientGroupRenamed':
      return `Renamed the ingredient group ${quoteText(change.previousGroupName)} to ${quoteText(change.groupName)}`
    case 'IngredientLineAdded':
      return `Added ${formatLineText(line!, units)}${formatPrepositionPhrase('to', change.groupName)}`
    case 'IngredientLineRemoved':
      return `Removed ${formatLineText(line!, units)}${formatPrepositionPhrase('from', change.groupName)}`
    case 'IngredientLineMoved':
      return `Moved ${getFood(line!)} from ${formatGroupLabel(change.previousGroupName)} to ${formatGroupLabel(change.groupName)}`
    case 'IngredientAmountChanged':
      return describeAmountChange(change, units)
    case 'IngredientFoodChanged':
      return `Food changed from ${quoteText(change.previousLine!.food)} to ${quoteText(line!.food)}`
    case 'IngredientSubRecipeChanged':
      return describeSubRecipeChange(change)
    case 'IngredientNoteChanged':
      return `${getLineLabel(line!)}: note ${quoteText(change.previousLine!.note)} → ${quoteText(line!.note)}`
    case 'IngredientTextChanged':
      return `${getLineLabel(line!)}: text ${quoteText(change.previousLine!.text)} → ${quoteText(line!.text)}`
    case 'StepGroupAdded':
      return change.groupName ? `Added the step group ${quoteText(change.groupName)}` : 'Added a step group'
    case 'StepGroupRemoved':
      return change.groupName ? `Removed the step group ${quoteText(change.groupName)}` : 'Removed a step group'
    case 'StepGroupRenamed':
      return `Renamed the step group ${quoteText(change.previousGroupName)} to ${quoteText(change.groupName)}`
    case 'StepAdded':
      return `Added the step ${quoteText(shortenText(step!.text))}${formatPrepositionPhrase('to', change.groupName)}`
    case 'StepRemoved':
      return `Removed the step ${quoteText(shortenText(step!.text))}${formatPrepositionPhrase('from', change.groupName)}`
    case 'StepMoved':
      return `Moved the step ${quoteText(shortenText(step!.text))} from ${formatGroupLabel(change.previousGroupName)} to ${formatGroupLabel(change.groupName)}`
    case 'StepTextChanged':
      return `Step changed: ${quoteText(shortenText(change.previousStep!.text))} → ${quoteText(shortenText(step!.text))}`
    case 'StepLinksChanged':
      return `Changed the linked ingredients in the step ${quoteText(shortenText(step!.text))}`
    case 'YieldChanged':
      return describeYieldChange(change)
    case 'PrepTimeChanged':
    case 'CookTimeChanged':
    case 'TotalTimeChanged':
      return describeTimeChange(change, timeLabels[change.kind])
    case 'NoteAdded':
      return `Note added: ${quoteText(shortenText(change.note!))}`
    case 'NoteRemoved':
      return `Note removed: ${quoteText(shortenText(change.note!))}`
    case 'NoteChanged':
      return `Note changed: ${quoteText(shortenText(change.previousNote!))} → ${quoteText(shortenText(change.note!))}`
    case 'TagAdded':
      return `Tag added: ${change.tag}`
    case 'TagRemoved':
      return `Tag removed: ${change.tag}`
    case 'PartsReordered':
      switch (change.part) {
        case 'Notes':
          return 'Reordered the notes'
        case 'IngredientGroups':
          return 'Reordered the ingredient groups'
        case 'IngredientLines':
          return `Reordered the ingredients${formatPrepositionPhrase('in', change.groupName)}`
        case 'StepGroups':
          return 'Reordered the step groups'
        default:
          return `Reordered the steps${formatPrepositionPhrase('in', change.groupName)}`
      }
  }
}

/** The changes as sentences. A line's text changes when its amount, food or note does, so the text change is left out then. */
export function describeChanges(changes: RecipeChangeDetail[], units: UnitSystem = 'us'): string[] {
  const explained = new Set(
    changes
      .filter((c) => c.kind === 'IngredientAmountChanged' || c.kind === 'IngredientFoodChanged' || c.kind === 'IngredientNoteChanged')
      .map((c) => c.line!.id),
  )
  return changes.filter((c) => !(c.kind === 'IngredientTextChanged' && explained.has(c.line!.id))).map((c) => describeChange(c, units))
}
