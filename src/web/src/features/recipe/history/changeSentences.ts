import type { IngredientLineDetail, RecipeChangeDetail, YieldDetail } from '@/api'
import { type Quantity, type UnitSystem, STRICT_TOLERANCE, displayQuantity, exact, findUnit, range, ratio, renderDisplayed, scaleYield, yieldText } from '@/kitchen'
import { formatAmount, fromFraction } from '../editor/quantityText'
import { formatMinutes } from '../servings'

const quote = (text: string | null) => (text ? `“${text}”` : 'nothing')

const shorten = (text: string) => (text.length > 80 ? `${text.slice(0, 79).trimEnd()}…` : text)

const capitalised = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

const exactText = (line: IngredientLineDetail) =>
  [formatAmount({ lo: fromFraction(line.quantity!), hi: line.quantityTo ? fromFraction(line.quantityTo) : undefined }), line.unit]
    .filter(Boolean)
    .join(' ')

function quantityOf(line: IngredientLineDetail): Quantity | null {
  const unit = line.unit ? findUnit(line.unit) : undefined
  if (!line.quantity || (line.unit && !unit)) return null
  try {
    const lo = fromFraction(line.quantity)
    return line.quantityTo ? range(lo, fromFraction(line.quantityTo), unit) : exact(lo, unit)
  } catch {
    return null
  }
}

/** The line's amount as the kitchen shows it, or the exact fraction when the kitchen cannot show it; null when there is none. */
function amountOf(line: IngredientLineDetail, units: UnitSystem) {
  if (!line.quantity) return null
  const quantity = quantityOf(line)
  return quantity ? renderDisplayed(displayQuantity(quantity, units, STRICT_TOLERANCE)) : exactText(line)
}

const foodOf = (line: IngredientLineDetail) => line.food ?? line.text

/** What a line is called in a sentence: its food, or its text when it has none. */
const labelOf = (line: IngredientLineDetail) => capitalised(foodOf(line))

/** "1 tsp salt": the amount, then the food or the text. A line whose text is its whole description reads as its text. */
const lineText = (line: IngredientLineDetail, units: UnitSystem) => {
  const amount = amountOf(line, units)
  return amount && line.food ? `${amount} ${line.food}` : line.text
}

/** A yield in words: "6 servings", "4 to 6 servings", "one 9-inch pie". The exact fractions are shown when the display would round them. */
function yieldWords(value: YieldDetail, exactly = false) {
  if (!value.amount) return value.unit ?? ''
  const lo = fromFraction(value.amount)
  const hi = value.amountTo ? fromFraction(value.amountTo) : undefined
  const amount = exactly ? formatAmount({ lo, hi }) : yieldText(scaleYield(lo, hi, ratio(1n)))
  return value.unit ? `${amount} ${value.unit}` : amount
}

function yieldChange(change: RecipeChangeDetail) {
  const before = change.previousYield
  const after = change.yield
  if (!before && after) return `Yield added: ${yieldWords(after)}`
  if (before && !after) return `Yield removed (was ${yieldWords(before)})`
  let from = yieldWords(before!)
  let to = yieldWords(after!)
  if (from === to) {
    from = yieldWords(before!, true)
    to = yieldWords(after!, true)
  }
  return `Yield changed from ${from} to ${to}`
}

const timeLabels = { PrepTimeChanged: 'Prep time', CookTimeChanged: 'Cook time', TotalTimeChanged: 'Total time' } as const

function timeChange(change: RecipeChangeDetail, label: string) {
  const before = change.previousMinutes === null || change.previousMinutes === undefined ? null : Number(change.previousMinutes)
  const after = change.minutes === null || change.minutes === undefined ? null : Number(change.minutes)
  if (before === null && after !== null) return `${label} added: ${formatMinutes(after)}`
  if (before !== null && after === null) return `${label} removed (was ${formatMinutes(before)})`
  return `${label} changed from ${formatMinutes(before!)} to ${formatMinutes(after!)}`
}

const within = (preposition: string, name: string | null) => (name ? ` ${preposition} ${name}` : '')

const groupLabel = (name: string | null) => name ?? 'the unnamed group'

function amountChange(change: RecipeChangeDetail, units: UnitSystem) {
  const before = change.previousLine!
  const after = change.line!
  let from = amountOf(before, units)
  let to = amountOf(after, units)
  if (from !== null && from === to) {
    from = exactText(before)
    to = exactText(after)
  }
  return `${labelOf(after)}: ${from ?? 'no amount'} → ${to ?? 'no amount'}`
}

function subRecipeChange(change: RecipeChangeDetail) {
  const before = change.previousLine!.subRecipe
  const line = change.line!
  if (!line.subRecipe) return `Removed the recipe link from ${labelOf(line)}`
  return before ? `Changed the recipe ${labelOf(line)} links to` : `Linked ${labelOf(line)} to a recipe`
}

/** One change as a sentence in recipe terms. Quantities come from the kitchen display code, never from raw numbers. */
export function describeChange(change: RecipeChangeDetail, units: UnitSystem = 'us'): string {
  const line = change.line
  const step = change.step
  switch (change.kind) {
    case 'TitleChanged':
      return `Title changed from ${quote(change.previousTitle)} to ${quote(change.title)}`
    case 'IngredientGroupAdded':
      return change.groupName ? `Added the ingredient group ${quote(change.groupName)}` : 'Added an ingredient group'
    case 'IngredientGroupRemoved':
      return change.groupName ? `Removed the ingredient group ${quote(change.groupName)}` : 'Removed an ingredient group'
    case 'IngredientGroupRenamed':
      return `Renamed the ingredient group ${quote(change.previousGroupName)} to ${quote(change.groupName)}`
    case 'IngredientLineAdded':
      return `Added ${lineText(line!, units)}${within('to', change.groupName)}`
    case 'IngredientLineRemoved':
      return `Removed ${lineText(line!, units)}${within('from', change.groupName)}`
    case 'IngredientLineMoved':
      return `Moved ${foodOf(line!)} from ${groupLabel(change.previousGroupName)} to ${groupLabel(change.groupName)}`
    case 'IngredientAmountChanged':
      return amountChange(change, units)
    case 'IngredientFoodChanged':
      return `Food changed from ${quote(change.previousLine!.food)} to ${quote(line!.food)}`
    case 'IngredientSubRecipeChanged':
      return subRecipeChange(change)
    case 'IngredientNoteChanged':
      return `${labelOf(line!)}: note ${quote(change.previousLine!.note)} → ${quote(line!.note)}`
    case 'IngredientTextChanged':
      return `${labelOf(line!)}: text ${quote(change.previousLine!.text)} → ${quote(line!.text)}`
    case 'StepGroupAdded':
      return change.groupName ? `Added the step group ${quote(change.groupName)}` : 'Added a step group'
    case 'StepGroupRemoved':
      return change.groupName ? `Removed the step group ${quote(change.groupName)}` : 'Removed a step group'
    case 'StepGroupRenamed':
      return `Renamed the step group ${quote(change.previousGroupName)} to ${quote(change.groupName)}`
    case 'StepAdded':
      return `Added the step ${quote(shorten(step!.text))}${within('to', change.groupName)}`
    case 'StepRemoved':
      return `Removed the step ${quote(shorten(step!.text))}${within('from', change.groupName)}`
    case 'StepMoved':
      return `Moved the step ${quote(shorten(step!.text))} from ${groupLabel(change.previousGroupName)} to ${groupLabel(change.groupName)}`
    case 'StepTextChanged':
      return `Step changed: ${quote(shorten(change.previousStep!.text))} → ${quote(shorten(step!.text))}`
    case 'StepLinksChanged':
      return `Changed the linked ingredients in the step ${quote(shorten(step!.text))}`
    case 'YieldChanged':
      return yieldChange(change)
    case 'PrepTimeChanged':
    case 'CookTimeChanged':
    case 'TotalTimeChanged':
      return timeChange(change, timeLabels[change.kind])
    case 'NoteAdded':
      return `Note added: ${quote(shorten(change.note!))}`
    case 'NoteRemoved':
      return `Note removed: ${quote(shorten(change.note!))}`
    case 'NoteChanged':
      return `Note changed: ${quote(shorten(change.previousNote!))} → ${quote(shorten(change.note!))}`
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
          return `Reordered the ingredients${within('in', change.groupName)}`
        case 'StepGroups':
          return 'Reordered the step groups'
        default:
          return `Reordered the steps${within('in', change.groupName)}`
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
