import { computed, reactive, ref, shallowRef } from 'vue'
import type { NewIngredientLine, NewRecipe, RecipeDetail, UpdatedIngredientLine, UpdatedRecipe } from '@/api'
import { parseIngredientLine } from '@/kitchen'
import { isTrailingBlank, moveGroup, moveItem, removeGroup, stepGroup, stepItem, type Delta } from './moves'
import { readPastedBlock } from './pastedBlock'
import { amountOf, formatAmount, fromFraction, readAmount, toFraction } from './quantityText'

export interface Chips {
  quantity: string
  unit: string
  food: string
  note: string
}

export type ChipName = keyof Chips

export interface LineDraft {
  key: string
  id?: string
  text: string
  /** False when the text could not be read: it is saved as typed, with no parts. */
  readable: boolean
  chips: Chips
  /** The person has changed a chip, so it no longer matches what the text says. */
  corrected: boolean
  /** Editing the text just replaced the person's corrections. */
  replaced: boolean
}

export interface IngredientGroupDraft {
  key: string
  id?: string
  name: string
  lines: LineDraft[]
}

export interface StepDraft {
  key: string
  id?: string
  text: string
}

export interface StepGroupDraft {
  key: string
  id?: string
  name: string
  steps: StepDraft[]
}

export interface RecipeDraft {
  title: string
  ingredientGroups: IngredientGroupDraft[]
  stepGroups: StepGroupDraft[]
}

export interface PasteSummary {
  lines: number
  groups: number
}

interface PasteRecord {
  summary: PasteSummary
  lineKeys: Set<string>
  groupKeys: Set<string>
  reused?: LineDraft
}

export interface FieldProblem {
  field: string
  message: string
}

let counter = 0
const nextKey = () => `k${++counter}`

const noChips = (): Chips => ({ quantity: '', unit: '', food: '', note: '' })

function parsedChips(text: string): Chips | null {
  const parsed = parseIngredientLine(text)
  if (parsed.food === undefined) return null
  const amount = amountOf(parsed.quantity)
  return {
    quantity: amount ? formatAmount(amount) : '',
    unit: parsed.quantity?.unit?.code ?? '',
    food: parsed.food,
    note: parsed.note ?? '',
  }
}

const sameChips = (a: Chips, b: Chips) => a.quantity === b.quantity && a.unit === b.unit && a.food === b.food && a.note === b.note

function storedChips(line: RecipeDetail['ingredientGroups'][number]['lines'][number]): Chips {
  let quantity = ''
  try {
    if (line.quantity) {
      const lo = fromFraction(line.quantity)
      quantity = formatAmount({ lo, hi: line.quantityTo ? fromFraction(line.quantityTo) : undefined })
    }
  } catch {
    quantity = ''
  }
  return { quantity, unit: line.unit ?? '', food: line.food ?? '', note: line.note ?? '' }
}

function blankLine(): LineDraft {
  return { key: nextKey(), text: '', readable: false, chips: noChips(), corrected: false, replaced: false }
}

const blankIngredientGroup = (): IngredientGroupDraft => ({ key: nextKey(), name: '', lines: [blankLine()] })
const blankStep = (): StepDraft => ({ key: nextKey(), text: '' })
const blankStepGroup = (): StepGroupDraft => ({ key: nextKey(), name: '', steps: [blankStep()] })

function draftOf(detail: RecipeDetail): RecipeDraft {
  return {
    title: detail.title,
    ingredientGroups: detail.ingredientGroups.map((group) => ({
      key: nextKey(),
      id: group.id,
      name: group.name ?? '',
      lines: group.lines.map((line) => {
        const chips = storedChips(line)
        const read = parsedChips(line.text)
        return {
          key: nextKey(),
          id: line.id,
          text: line.text,
          readable: line.food !== null || line.quantity !== null,
          chips,
          corrected: !read || !sameChips(chips, read),
          replaced: false,
        }
      }),
    })),
    stepGroups: detail.stepGroups.map((group) => ({
      key: nextKey(),
      id: group.id,
      name: group.name ?? '',
      steps: group.steps.map((step) => ({ key: nextKey(), id: step.id, text: step.text })),
    })),
  }
}

const blankDraft = (): RecipeDraft => ({
  title: '',
  ingredientGroups: [blankIngredientGroup()],
  stepGroups: [blankStepGroup()],
})

const isBlank = (text: string) => text.trim() === ''

const snapshotOf = (draft: RecipeDraft) =>
  JSON.stringify(
    {
      ...draft,
      ingredientGroups: draft.ingredientGroups.map((g) => ({ ...g, lines: g.lines.filter((l) => !isBlank(l.text)) })),
      stepGroups: draft.stepGroups.map((g) => ({ ...g, steps: g.steps.filter((x) => !isBlank(x.text)) })),
    },
    (name, value: unknown) => (name === 'key' || name === 'replaced' ? undefined : value),
  )

const optional = (text: string) => text.trim() || null

function lineBody(line: LineDraft): NewIngredientLine {
  const none = { quantity: null, quantityTo: null, unit: null, food: null, note: null }
  if (!line.readable) return { text: line.text, ...none }
  const reading = readAmount(line.chips.quantity)
  const amount = reading.ok ? reading.amount : undefined
  return {
    text: line.text,
    quantity: amount ? toFraction(amount.lo) : null,
    quantityTo: amount?.hi ? toFraction(amount.hi) : null,
    unit: optional(line.chips.unit),
    food: optional(line.chips.food),
    note: optional(line.chips.note),
  }
}

const lineKind = { items: (group: IngredientGroupDraft) => group.lines, isBlank: (line: LineDraft) => isBlank(line.text) }
const stepKind = { items: (group: StepGroupDraft) => group.steps, isBlank: (step: StepDraft) => isBlank(step.text) }

const withId = <T extends object>(id: string | undefined, body: T) => ({ id: id ?? null, ...body })

export function createRecipeEditor(detail?: RecipeDetail) {
  const draft = reactive<RecipeDraft>(detail ? draftOf(detail) : blankDraft())
  const baseline = ref(snapshotOf(draft))
  let version: RecipeDetail['version'] | null = detail?.version ?? null

  const dirty = computed(() => snapshotOf(draft) !== baseline.value)

  const pasteRecord = shallowRef<PasteRecord | null>(null)
  const pasted = computed(() => pasteRecord.value?.summary ?? null)
  const untouchedSincePaste = ref(false)
  const pastedIsFresh = computed(() => pasteRecord.value !== null && untouchedSincePaste.value)

  function typedSincePaste() {
    untouchedSincePaste.value = false
  }

  function setLineText(line: LineDraft, text: string) {
    typedSincePaste()
    readText(line, text)
  }

  function readText(line: LineDraft, text: string) {
    line.text = text
    const read = parsedChips(text)
    if (read === null) {
      if (line.corrected) line.replaced = true
      line.readable = false
      line.chips = noChips()
      line.corrected = false
      return
    }
    if (line.corrected && !sameChips(line.chips, read)) line.replaced = true
    line.readable = true
    line.chips = read
    line.corrected = false
  }

  function setChip(line: LineDraft, chip: ChipName, value: string) {
    typedSincePaste()
    line.chips[chip] = value
    line.corrected = true
    line.replaced = false
  }

  function addLine(group: IngredientGroupDraft) {
    const line = blankLine()
    group.lines.push(line)
    return group.lines[group.lines.length - 1]!
  }

  const removeFrom = <T>(items: T[], item: T) => {
    const at = items.indexOf(item)
    if (at >= 0) items.splice(at, 1)
  }

  function addIngredientGroup() {
    draft.ingredientGroups.push(blankIngredientGroup())
    return draft.ingredientGroups[draft.ingredientGroups.length - 1]!
  }

  function addStep(group: StepGroupDraft) {
    group.steps.push(blankStep())
    return group.steps[group.steps.length - 1]!
  }

  function addStepGroup() {
    draft.stepGroups.push(blankStepGroup())
    return draft.stepGroups[draft.stepGroups.length - 1]!
  }

  function paste(group: IngredientGroupDraft, line: LineDraft, text: string): PasteSummary | null {
    const block = readPastedBlock(text)
    const at = group.lines.indexOf(line)
    if (block.rows < 2 || at < 0) return null

    const record: PasteRecord = { summary: { lines: 0, groups: 0 }, lineKeys: new Set(), groupKeys: new Set() }
    const made = (text: string) => {
      const created = blankLine()
      readText(created, text)
      record.lineKeys.add(created.key)
      return created
    }

    const [first, ...rest] = block.lines
    if (first !== undefined) {
      const reuse = isBlank(line.text) && !isTrailingBlank(lineKind, group, line)
      if (reuse) {
        readText(line, first)
        record.reused = line
        group.lines.splice(at + 1, 0, ...rest.map(made))
      } else {
        group.lines.splice(at, 0, ...block.lines.map(made))
      }
    }

    const created = block.groups.map(({ name, lines }) => {
      const key = nextKey()
      record.groupKeys.add(key)
      return { key, name, lines: [...lines.map(made), blankLine()] }
    })
    draft.ingredientGroups.splice(draft.ingredientGroups.indexOf(group) + 1, 0, ...created)

    record.summary = { lines: block.rows - created.length, groups: created.length }
    pasteRecord.value = record
    untouchedSincePaste.value = true
    return record.summary
  }

  function undoPaste(): PasteSummary | null {
    const record = pasteRecord.value
    if (!record) return null
    pasteRecord.value = null
    for (const group of draft.ingredientGroups) group.lines = group.lines.filter((line) => !record.lineKeys.has(line.key))
    for (const group of draft.ingredientGroups.filter((g) => record.groupKeys.has(g.key)))
      removeGroup(lineKind, draft.ingredientGroups, group)
    const reused = record.reused
    if (reused && draft.ingredientGroups.some((group) => group.lines.includes(reused))) {
      Object.assign(reused, blankLine(), { key: reused.key, id: reused.id })
    }
    return record.summary
  }

  function pruneBlanks() {
    for (const group of draft.ingredientGroups) group.lines = group.lines.filter((line) => !isBlank(line.text))
    for (const group of draft.stepGroups) group.steps = group.steps.filter((step) => !isBlank(step.text))
    const emptyNew = <G extends { id?: string; name: string }>(group: G, count: number) =>
      group.id === undefined && isBlank(group.name) && count === 0
    const keep = <G extends { id?: string; name: string }>(groups: G[], count: (group: G) => number) => {
      const kept = groups.filter((group) => !emptyNew(group, count(group)))
      return kept.length > 0 ? kept : groups.slice(0, 1)
    }
    draft.ingredientGroups = keep(draft.ingredientGroups, (group) => group.lines.length)
    draft.stepGroups = keep(draft.stepGroups, (group) => group.steps.length)
    for (const group of draft.ingredientGroups) group.lines.push(blankLine())
    for (const group of draft.stepGroups) group.steps.push(blankStep())
  }

  /** Drops what is blank, then names what stops a save. Nothing is sent while this returns a problem. */
  function check(): FieldProblem[] {
    pasteRecord.value = null
    pruneBlanks()
    const problems: FieldProblem[] = []
    if (isBlank(draft.title)) problems.push({ field: 'title', message: 'Enter a title for the recipe.' })
    draft.ingredientGroups.forEach((group, g) =>
      group.lines.forEach((line, l) => {
        if (line.readable && !readAmount(line.chips.quantity).ok)
          problems.push({
            field: `ingredientGroups[${g}].lines[${l}].quantity`,
            message: 'Enter an amount such as 2, 1 1/2 or 1 to 2, or leave it empty.',
          })
      }),
    )
    return problems
  }

  const filled = (group: IngredientGroupDraft) => group.lines.filter((line) => !isBlank(line.text))

  const stepGroupsBody = () =>
    draft.stepGroups.map((group) => ({
      group,
      name: optional(group.name),
      steps: group.steps.filter((step) => !isBlank(step.text)),
    }))

  function toNewRecipe(): NewRecipe {
    return {
      title: draft.title.trim(),
      ingredientGroups: draft.ingredientGroups.map((group) => ({
        name: optional(group.name),
        lines: filled(group).map(lineBody),
      })),
      stepGroups: stepGroupsBody().map(({ name, steps }) => ({ name, steps: steps.map((step) => step.text) })),
    }
  }

  function toUpdatedRecipe(): UpdatedRecipe {
    return {
      version,
      title: draft.title.trim(),
      ingredientGroups: draft.ingredientGroups.map((group) =>
        withId(group.id, {
          name: optional(group.name),
          lines: filled(group).map((line): UpdatedIngredientLine => withId(line.id, lineBody(line))),
        }),
      ),
      stepGroups: stepGroupsBody().map(({ group, name, steps }) =>
        withId(group.id, { name, steps: steps.map((step) => withId(step.id, { text: step.text })) }),
      ),
    }
  }

  const canRemoveIngredientGroup = computed(() => draft.ingredientGroups.length > 1)
  const canRemoveStepGroup = computed(() => draft.stepGroups.length > 1)

  const markSaved = () => {
    pasteRecord.value = null
    baseline.value = snapshotOf(draft)
  }

  function reset(latest: RecipeDetail) {
    pasteRecord.value = null
    Object.assign(draft, draftOf(latest))
    version = latest.version
    markSaved()
  }

  function set<T extends object, K extends keyof T>(target: T, key: K, value: T[K]) {
    typedSincePaste()
    target[key] = value
  }

  return {
    draft,
    dirty,
    set,
    setLineText,
    setChip,
    addLine,
    paste,
    undoPaste,
    pasted,
    pastedIsFresh,
    removeLine: (group: IngredientGroupDraft, line: LineDraft) => removeFrom(group.lines, line),
    addIngredientGroup,
    addStep,
    removeStep: (group: StepGroupDraft, step: StepDraft) => removeFrom(group.steps, step),
    addStepGroup,
    moveLine: (line: LineDraft, to: IngredientGroupDraft, index: number) => moveItem(lineKind, draft.ingredientGroups, line, to, index),
    stepLine: (line: LineDraft, delta: Delta) => stepItem(lineKind, draft.ingredientGroups, line, delta),
    moveIngredientGroup: (group: IngredientGroupDraft, index: number) => moveGroup(draft.ingredientGroups, group, index),
    stepIngredientGroup: (group: IngredientGroupDraft, delta: Delta) => stepGroup(draft.ingredientGroups, group, delta),
    removeIngredientGroup: (group: IngredientGroupDraft) => removeGroup(lineKind, draft.ingredientGroups, group),
    canRemoveIngredientGroup,
    isPlaceholderLine: (group: IngredientGroupDraft, line: LineDraft) => isTrailingBlank(lineKind, group, line),
    isPlaceholderStep: (group: StepGroupDraft, step: StepDraft) => isTrailingBlank(stepKind, group, step),
    moveStep: (step: StepDraft, to: StepGroupDraft, index: number) => moveItem(stepKind, draft.stepGroups, step, to, index),
    stepStep: (step: StepDraft, delta: Delta) => stepItem(stepKind, draft.stepGroups, step, delta),
    moveStepGroup: (group: StepGroupDraft, index: number) => moveGroup(draft.stepGroups, group, index),
    stepStepGroup: (group: StepGroupDraft, delta: Delta) => stepGroup(draft.stepGroups, group, delta),
    removeStepGroup: (group: StepGroupDraft) => removeGroup(stepKind, draft.stepGroups, group),
    canRemoveStepGroup,
    check,
    toNewRecipe,
    toUpdatedRecipe,
    markSaved,
    reset,
  }
}

export type RecipeEditor = ReturnType<typeof createRecipeEditor>
