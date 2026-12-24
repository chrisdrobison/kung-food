import { computed, reactive, ref } from 'vue'
import type { IngredientLineDetail, NewIngredientLine, NewRecipe, RecipeDetail, StepLinkRequest, IngredientLineUpdate, RecipeUpdate } from '@/api'
import { parseIngredientLine } from '@/kitchen'
import { relink, replaceMention, type LinkSpan } from './linkSpans'
import type { AppIconName } from '@/ui/icons'
import { filterMentionOptions, type Mention, type MentionOption } from '@/ui/mention'
import type { AiReview } from './aiReview'
import { createEditHistory } from './editHistory'
import { joinGroupAbove, moveGroup, moveItem, stepGroup, stepItem, type Delta, type Removal } from './moves'
import { readPastedBlock } from './pastedBlock'
import { toAmount, formatAmount, fromFraction, readAmountText, toFraction } from './quantityText'
import { placeNameInStep } from './stepWords'
import { addNotice, addTags, buildTagKey } from '../tags'
import { createBlankFacts, checkFacts, buildFactsBody, toFactsFromRecipe, listFilledNotes, createNoteKey, type FactsDraft, type NoteDraft } from './recipeFacts'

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
  /** The recipe of the household this line uses. */
  subRecipe?: SubRecipe
  /** Set on a line read from an imported page: the text as the page gave it, and whether the parser was unsure of it. */
  imported?: { original: string; unsure: boolean; doubtful?: boolean; suggestedByAi?: boolean; pasted?: boolean; file?: boolean; checked?: boolean }
}

/** True for an imported line that was doubted or suggested by AI and has not been looked at. */
export const needsCheck = (line: LineDraft) =>
  line.imported !== undefined && !line.imported.checked && Boolean(line.imported.suggestedByAi || line.imported.unsure || line.imported.doubtful)

export type OpenKind = 'line' | 'ingredient-heading' | 'step' | 'step-heading' | 'note'

export type ListKind = 'ingredient' | 'step'

/** A photo change waiting to be saved, which is undone with the rest. */
export interface PhotoChange {
  capture: () => unknown
  restore: (kept: unknown) => void
  isSame: (kept: unknown) => boolean
  isRemoved?: () => boolean
}

/** What the page that gave the draft does while the recipe is made. */
export interface RecipeCreation {
  stopReading: () => void
  resumeReading: () => void
  notePhotoOutcome: (keptPhoto: boolean) => void
}

export interface SubRecipe {
  id: string
  title: string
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
  /** Spans of the text that link ingredient lines, by the line draft's key. */
  links: LinkSpan[]
}

export interface StepGroupDraft {
  key: string
  id?: string
  name: string
  steps: StepDraft[]
}

export interface RecipeDraft extends FactsDraft {
  title: string
  ingredientGroups: IngredientGroupDraft[]
  stepGroups: StepGroupDraft[]
}

/** What the editor starts from when a recipe is made from an import's reviewed draft. */
export interface ImportedDraft {
  importId: string
  draft: RecipeDraft
  /** Set when a model filled in anything: the member must confirm it before the recipe is saved. */
  ai?: AiReview
  /** What to send as `keepPhoto`, given whether the member removed the copied photo; undefined when the import has none. Read when saving. */
  keepPhoto?: (removed: boolean) => boolean | undefined
  creation?: RecipeCreation
  /** Where the draft was read from, said above the title. */
  from?: { text: string; icon: AppIconName }
}

export interface PasteSummary {
  lines: number
  groups: number
}

export interface FieldProblem {
  field: string
  message: string
}

let counter = 0
export const createKey = () => `k${++counter}`

export const createEmptyChips = (): Chips => ({ quantity: '', unit: '', food: '', note: '' })

export function parseChips(text: string): Chips | null {
  const parsed = parseIngredientLine(text)
  if (parsed.food === undefined) return null
  const amount = toAmount(parsed.quantity)
  return {
    quantity: amount ? formatAmount(amount) : '',
    unit: parsed.quantity?.unit?.code ?? '',
    food: parsed.food,
    note: parsed.note ?? '',
  }
}

export const areSameChips = (a: Chips, b: Chips) => a.quantity === b.quantity && a.unit === b.unit && a.food === b.food && a.note === b.note

export function toChips(line: Pick<IngredientLineDetail, 'quantity' | 'quantityTo' | 'unit' | 'food' | 'note'>): Chips {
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

function createBlankLine(): LineDraft {
  return { key: createKey(), text: '', readable: false, chips: createEmptyChips(), corrected: false, replaced: false }
}

export const createBlankIngredientGroup = (): IngredientGroupDraft => ({ key: createKey(), name: '', lines: [] })
export const createBlankStep = (): StepDraft => ({ key: createKey(), text: '', links: [] })
export const createBlankStepGroup = (): StepGroupDraft => ({ key: createKey(), name: '', steps: [] })

type StepDetail = RecipeDetail['stepGroups'][number]['steps'][number]

/** A stored step's links; a copy cached before links existed has none. */
function getStepLinks(step: StepDetail, lineKeys: Map<string, string>): LinkSpan[] {
  const links = (step.links as StepDetail['links'] | undefined) ?? []
  return links.flatMap((link) => {
    const lineKey = lineKeys.get(link.lineId)
    return lineKey === undefined ? [] : [{ lineKey, start: Number(link.start), length: Number(link.length) }]
  })
}

function toDraft(detail: RecipeDetail): RecipeDraft {
  const lineKeys = new Map<string, string>()
  return {
    title: detail.title,
    ingredientGroups: detail.ingredientGroups.map((group) => ({
      key: createKey(),
      id: group.id,
      name: group.name ?? '',
      lines: group.lines.map((line) => {
        const chips = toChips(line)
        const read = parseChips(line.text)
        const key = createKey()
        lineKeys.set(line.id, key)
        return {
          key,
          id: line.id,
          text: line.text,
          readable: line.food !== null || line.quantity !== null,
          chips,
          corrected: !read || !areSameChips(chips, read),
          replaced: false,
          ...(line.subRecipe ? { subRecipe: { id: line.subRecipe.id, title: line.subRecipe.title } } : {}),
        }
      }),
    })),
    stepGroups: detail.stepGroups.map((group) => ({
      key: createKey(),
      id: group.id,
      name: group.name ?? '',
      steps: group.steps.map((step) => ({
        key: createKey(),
        id: step.id,
        text: step.text,
        links: getStepLinks(step, lineKeys),
      })),
    })),
    ...toFactsFromRecipe(detail),
  }
}

const createBlankDraft = (): RecipeDraft => ({
  title: '',
  ingredientGroups: [{ ...createBlankIngredientGroup(), lines: [createBlankLine()] }],
  stepGroups: [createBlankStepGroup()],
  ...createBlankFacts(),
})

const isBlank = (text: string) => text.trim() === ''

/** A group added here that has no name and nothing in it, which is left out. */
const isEmptyNewGroup = (group: { id?: string; name: string }, count: number) => group.id === undefined && group.name.trim() === '' && count === 0

const copyDraft = <T>(value: T): T => JSON.parse(JSON.stringify(value)) as T

/**
 * Puts what is under a heading made here that has no name back into the group above, or, when it was moved to the top,
 * into the unnamed group after it. `made` holds the keys of the groups made here.
 */
function joinBlankHeadings<G extends { key: string; name: string }>(groups: G[], items: (group: G) => unknown[], made: ReadonlySet<string>, openKey?: string) {
  const isUnnamed = (group: G) => made.has(group.key) && isBlank(group.name) && group.key !== openKey
  for (let at = groups.length - 1; at > 0; at--)
    if (isUnnamed(groups[at]!)) {
      items(groups[at - 1]!).push(...items(groups[at]!))
      groups.splice(at, 1)
    }
  const [first, next] = groups
  if (first && next && isUnnamed(first) && isBlank(next.name)) {
    items(next).unshift(...items(first))
    groups.shift()
  }
}

function buildSnapshot(draft: RecipeDraft, made: ReadonlySet<string>) {
  const ingredientGroups = draft.ingredientGroups.map((g) => ({ ...g, lines: g.lines.filter((l) => !isBlank(l.text)) }))
  const stepGroups = draft.stepGroups.map((g) => ({ ...g, steps: g.steps.filter((x) => !isBlank(x.text)) }))
  joinBlankHeadings(ingredientGroups, (g) => g.lines, made)
  joinBlankHeadings(stepGroups, (g) => g.steps, made)
  return JSON.stringify(
    {
      ...draft,
      ingredientGroups: ingredientGroups.filter((g) => !isEmptyNewGroup(g, g.lines.length)),
      stepGroups: stepGroups.filter((g) => !isEmptyNewGroup(g, g.steps.length)),
      notes: listFilledNotes(draft.notes),
    },
    (name, value: unknown) => (name === 'key' || name === 'replaced' || name === 'corrected' ? undefined : value),
  )
}

const toNullIfBlank = (text: string) => text.trim() || null

export function buildLineBody(line: LineDraft): NewIngredientLine {
  const none = { quantity: null, quantityTo: null, unit: null, food: null, note: null }
  const uses = line.subRecipe ? { subRecipeId: line.subRecipe.id } : {}
  if (!line.readable) return { text: line.text, ...none, ...uses }
  const reading = readAmountText(line.chips.quantity)
  const amount = reading.ok ? reading.amount : undefined
  return {
    text: line.text,
    quantity: amount ? toFraction(amount.lo) : null,
    quantityTo: amount?.hi ? toFraction(amount.hi) : null,
    unit: toNullIfBlank(line.chips.unit),
    food: toNullIfBlank(line.chips.food),
    note: toNullIfBlank(line.chips.note),
    ...uses,
  }
}

const lineKind = { items: (group: IngredientGroupDraft) => group.lines, isBlank: (line: LineDraft) => isBlank(line.text) }
const stepKind = { items: (group: StepGroupDraft) => group.steps, isBlank: (step: StepDraft) => isBlank(step.text) }

const listFilledLines = (group: IngredientGroupDraft) => group.lines.filter((line) => !isBlank(line.text))

const getLineLabel = (line: LineDraft) => line.chips.food.trim() || line.text.trim()

const withRef = <T extends object>(body: T, ref: string | null) => (ref === null ? body : { ...body, ref })

const withId = <T extends object>(id: string | undefined, body: T) => ({ id: id ?? null, ...body })

const removeFrom = <T>(items: T[], item: T) => {
  const at = items.indexOf(item)
  if (at >= 0) items.splice(at, 1)
}

const buildFieldKey = (target: object, field: string) => `${(target as { key?: string }).key ?? ''}:${field}`

export function createRecipeEditor(source?: RecipeDetail | ImportedDraft, photo?: PhotoChange) {
  const imported = source && 'draft' in source ? source : undefined
  const detail = source && !imported ? (source as RecipeDetail) : undefined
  const importId = imported?.importId
  const ai = imported?.ai
  const draft = reactive<RecipeDraft>(imported ? imported.draft : detail ? toDraft(detail) : createBlankDraft())
  /** The groups made here by a heading, and those that hold the first rows of a recipe stored with none. */
  const madeGroups = new Set<string>()
  const firstGroups = new Set<string>()
  const takeSnapshot = () => buildSnapshot(draft, madeGroups)
  const baseline = ref(takeSnapshot())
  let version: RecipeDetail['version'] | null = detail?.version ?? null

  const dirty = computed(() => takeSnapshot() !== baseline.value)

  const history = createEditHistory({
    capture: () => ({ draft: copyDraft(draft), image: takeSnapshot(), photo: photo?.capture() }),
    restore: (kept) => {
      Object.assign(draft, copyDraft(kept.draft))
      photo?.restore(kept.photo)
    },
    isSame: (kept) => takeSnapshot() === kept.image && (photo?.isSame(kept.photo) ?? true),
  })
  const { change } = history

  const listLines = () => draft.ingredientGroups.flatMap((group) => group.lines)
  const findLine = (key: string) => listLines().find((line) => line.key === key)

  /** A line typed back to what it was before this change gets its parts back with it. */
  function restoreIfTypedBack(line: LineDraft, field: string, before: RecipeDraft) {
    const was = before.ingredientGroups.flatMap((group) => group.lines).find((candidate) => candidate.key === line.key)
    if (!was || was.text !== line.text || (field !== 'text' && !areSameChips(was.chips, line.chips))) return
    line.readable = was.readable
    line.chips = { ...was.chips }
    line.corrected = was.corrected
    line.replaced = false
    if (line.imported) line.imported.checked = was.imported?.checked
  }

  function typeLine(line: LineDraft, field: string, apply: () => void) {
    history.type(
      buildFieldKey(line, field),
      (before) => {
        apply()
        if (line.imported) line.imported.checked = true
        restoreIfTypedBack(line, field, before.draft)
      },
      line.key,
    )
  }

  function readText(line: LineDraft, text: string) {
    line.text = text
    const read = parseChips(text)
    if (read === null) {
      if (line.corrected) line.replaced = true
      line.readable = false
      line.chips = createEmptyChips()
      line.corrected = false
      return
    }
    if (line.corrected && !areSameChips(line.chips, read)) line.replaced = true
    line.readable = true
    line.chips = read
    line.corrected = false
  }

  const setLineText = (line: LineDraft, text: string) => typeLine(line, 'text', () => readText(line, text))

  function setChip(line: LineDraft, chip: ChipName, value: string) {
    const apply = () => {
      line.chips[chip] = value
      line.corrected = true
      line.replaced = false
    }
    // A unit is picked, not typed.
    if (chip !== 'unit') return typeLine(line, chip, apply)
    change(() => {
      apply()
      if (line.imported) line.imported.checked = true
    }, line.key)
  }

  const markChecked = (line: LineDraft) =>
    change(() => {
      if (line.imported) line.imported.checked = true
    }, line.key)

  const setLineRecipe = (line: LineDraft, subRecipe: SubRecipe | null) =>
    change(() => {
      if (subRecipe) line.subRecipe = { id: subRecipe.id, title: subRecipe.title }
      else delete line.subRecipe
    }, line.key)

  /** Drops the links to lines the recipe no longer has, so a step keeps its text and loses the link. */
  function pruneLinks() {
    const present = new Set(draft.ingredientGroups.flatMap((group) => listFilledLines(group)).map((line) => line.key))
    for (const group of draft.stepGroups)
      for (const step of group.steps) {
        const kept = step.links.filter((link) => present.has(link.lineKey))
        if (kept.length !== step.links.length) step.links = kept
      }
  }

  const removeLine = (group: IngredientGroupDraft, line: LineDraft) =>
    change(() => {
      removeFrom(group.lines, line)
      pruneLinks()
    }, line.key)

  const removeStep = (group: StepGroupDraft, step: StepDraft) => change(() => removeFrom(group.steps, step), step.key)

  const setStepText = (step: StepDraft, text: string) =>
    history.type(
      buildFieldKey(step, 'text'),
      (before) => {
        const was = before.draft.stepGroups.flatMap((group) => group.steps).find((candidate) => candidate.key === step.key)
        step.links = was?.text === text ? was.links.map((link) => ({ ...link })) : relink(step.links, step.text, text)
        step.text = text
      },
      step.key,
    )

  function listLinkableLines(): (MentionOption & { lineKey: string })[] {
    return draft.ingredientGroups
      .flatMap((group) => listFilledLines(group))
      .map((line) => ({ id: line.key, lineKey: line.key, label: getLineLabel(line), detail: line.text.trim() }))
  }

  function getMentionOptions(mention: Mention) {
    return filterMentionOptions(listLinkableLines(), mention.query)
  }

  const addLink = (step: StepDraft, link: LinkSpan) => (step.links = [...step.links, link].sort((a, b) => a.start - b.start))

  /** Replaces the `@query` with the line's name and links the inserted text; returns where the caret goes. */
  function linkLine(step: StepDraft, mention: Mention, lineKey: string) {
    const target = listLinkableLines().find((option) => option.lineKey === lineKey)
    if (!target) return null
    return change(() => {
      const replaced = replaceMention(step.text, mention, target.label, step.links)
      step.text = replaced.text
      step.links = replaced.links
      addLink(step, { lineKey, ...replaced.inserted })
      return replaced.caret
    }, step.key)
  }

  function linkIngredient(step: StepDraft, lineKey: string) {
    const target = listLinkableLines().find((option) => option.lineKey === lineKey)
    if (!target) return
    change(() => {
      const placed = placeNameInStep(step.text, target.label, step.links)
      step.text = placed.text
      addLink(step, { lineKey, start: placed.start, length: placed.length })
    }, step.key)
  }

  const unlinkIngredient = (step: StepDraft, lineKey: string) =>
    change(() => (step.links = step.links.filter((link) => link.lineKey !== lineKey)), step.key)

  function getLinkLabel(link: Pick<LinkSpan, 'lineKey'>) {
    const line = findLine(link.lineKey)
    return line ? getLineLabel(line) : ''
  }

  const insertAfter = <T>(items: T[], after: T | undefined, item: T) => items.splice(after === undefined ? items.length : items.indexOf(after) + 1, 0, item)

  function addLine(group: IngredientGroupDraft, after?: LineDraft) {
    const line = createBlankLine()
    history.start(buildFieldKey(line, 'text'), () => insertAfter(group.lines, after, line), line.key)
    return group.lines.find((candidate) => candidate.key === line.key)!
  }

  function addStep(group: StepGroupDraft, after?: StepDraft) {
    const step = createBlankStep()
    history.start(buildFieldKey(step, 'text'), () => insertAfter(group.steps, after, step), step.key)
    return group.steps.find((candidate) => candidate.key === step.key)!
  }

  function addNote() {
    const note: NoteDraft = { key: createNoteKey(), text: '' }
    history.start(buildFieldKey(note, 'text'), () => draft.notes.push(note), note.key)
    return draft.notes[draft.notes.length - 1]!
  }

  const listGroups = (list: ListKind): { key: string; name: string }[] => (list === 'ingredient' ? draft.ingredientGroups : draft.stepGroups)
  const listItems = (list: ListKind, group: { key: string }) =>
    list === 'ingredient' ? (group as IngredientGroupDraft).lines : (group as StepGroupDraft).steps

  function createGroup(list: ListKind, items: (LineDraft | StepDraft)[] = []) {
    return list === 'ingredient'
      ? { ...createBlankIngredientGroup(), lines: items as LineDraft[] }
      : { ...createBlankStepGroup(), steps: items as StepDraft[] }
  }

  /** Puts a new group into the list; its name, typed next, is part of the same change. */
  function insertGroup(list: ListKind, at: number, group: { key: string; name: string }, before?: () => void) {
    const groups = listGroups(list)
    madeGroups.add(group.key)
    history.start(
      buildFieldKey(group, 'name'),
      () => {
        before?.()
        groups.splice(at, 0, group)
      },
      group.key,
    )
    return groups[at]!
  }

  /** The list's last group, made when a stored recipe has none. */
  function findLastGroup(list: ListKind) {
    const groups = listGroups(list)
    if (groups.length === 0) {
      const group = createGroup(list)
      firstGroups.add(group.key)
      groups.push(group)
    }
    return groups[groups.length - 1]!
  }

  const addToLastGroup = (list: ListKind) =>
    list === 'ingredient' ? addLine(findLastGroup(list) as IngredientGroupDraft) : addStep(findLastGroup(list) as StepGroupDraft)

  /** The group whose heading is named next: the last one when it has no name and nothing in it, else a new one. */
  function addHeading(list: ListKind) {
    const groups = listGroups(list)
    const last = findLastGroup(list)
    if (isBlank(last.name) && listItems(list, last).every((item) => isBlank(item.text))) return last
    return insertGroup(list, groups.length, createGroup(list))
  }

  /** The group whose heading is named to put one above this line or step. */
  function splitAt(list: ListKind, itemKey: string) {
    const groups = listGroups(list)
    const at = groups.findIndex((group) => listItems(list, group).some((item) => item.key === itemKey))
    const group = groups[at]
    if (!group) return null
    const items = listItems(list, group)
    const from = items.findIndex((item) => item.key === itemKey)
    if (from === 0) return isBlank(group.name) ? group : null
    const moved = items.slice(from)
    return insertGroup(list, at + 1, createGroup(list, moved), () => items.splice(from))
  }

  /** Removes what was opened and left blank; it is not a change of its own. */
  function discardIfBlank(kind: OpenKind, key: string) {
    if (kind === 'note') {
      draft.notes = draft.notes.filter((note) => note.key !== key || !isBlank(note.text))
    } else if (kind === 'line' || kind === 'step') {
      const groups: (IngredientGroupDraft | StepGroupDraft)[] = kind === 'line' ? draft.ingredientGroups : draft.stepGroups
      for (const group of groups) {
        const items: (LineDraft | StepDraft)[] = 'lines' in group ? group.lines : group.steps
        const item = items.find((candidate) => candidate.key === key)
        if (item && isBlank(item.text)) removeFrom(items, item)
      }
      pruneLinks()
    } else joinHeadings()
    history.settle()
  }

  function paste(group: IngredientGroupDraft, line: LineDraft, text: string): PasteSummary | null {
    const block = readPastedBlock(text)
    const at = group.lines.indexOf(line)
    if (block.rows < 2 || at < 0) return null

    const buildPastedLine = (text: string) => {
      const created = createBlankLine()
      readText(created, text)
      return created
    }

    return change(() => {
      const [first, ...rest] = block.lines
      if (first !== undefined) {
        if (isBlank(line.text)) {
          readText(line, first)
          group.lines.splice(at + 1, 0, ...rest.map(buildPastedLine))
        } else {
          group.lines.splice(at, 0, ...block.lines.map(buildPastedLine))
        }
      }
      const created = block.groups.map(({ name, lines }) => ({ key: createKey(), name, lines: lines.map(buildPastedLine) }))
      for (const { key } of created) madeGroups.add(key)
      draft.ingredientGroups.splice(draft.ingredientGroups.indexOf(group) + 1, 0, ...created)
      return { lines: block.rows - created.length, groups: created.length }
    }, line.key)
  }

  /** Drops the blank rows, keeping a last one that is open so no other row changes place. */
  function pruneBlankRows(openKey?: string) {
    const keepRows = <T extends { key: string; text: string }>(rows: T[]) =>
      rows.filter((row, at) => !isBlank(row.text) || (row.key === openKey && at === rows.length - 1))
    for (const group of draft.ingredientGroups) group.lines = keepRows(group.lines)
    for (const group of draft.stepGroups) group.steps = keepRows(group.steps)
    draft.notes = keepRows(draft.notes)
    pruneLinks()
  }

  function pruneEmptyGroups() {
    const keep = <G extends { key: string; id?: string; name: string }>(groups: G[], count: (group: G) => number) => {
      const kept = groups.filter((group) => !isEmptyNewGroup(group, count(group)))
      return kept.length > 0 ? kept : groups.slice(0, 1).filter((group) => !madeGroups.has(group.key) && !firstGroups.has(group.key))
    }
    draft.ingredientGroups = keep(draft.ingredientGroups, (group) => group.lines.length)
    draft.stepGroups = keep(draft.stepGroups, (group) => group.steps.length)
  }

  function joinHeadings(openKey?: string) {
    joinBlankHeadings(draft.ingredientGroups, (group) => group.lines, madeGroups, openKey)
    joinBlankHeadings(draft.stepGroups, (group) => group.steps, madeGroups, openKey)
  }

  /** Takes the last change back, without the blank rows and headings that were open when it was made. */
  function undo(openKey?: string) {
    const undone = history.undo()
    if (undone) {
      joinHeadings(openKey)
      pruneBlankRows(openKey)
      history.settle()
    }
    return undone
  }

  /** Drops what is blank, then names what stops a save. Nothing is sent while this returns a problem. */
  function check(openKey?: string): FieldProblem[] {
    joinHeadings()
    pruneBlankRows(openKey)
    pruneEmptyGroups()
    const problems: FieldProblem[] = []
    if (isBlank(draft.title)) problems.push({ field: 'title', message: 'Enter a title for the recipe.' })
    draft.ingredientGroups.forEach((group, g) =>
      group.lines.forEach((line, l) => {
        if (line.readable && !readAmountText(line.chips.quantity).ok)
          problems.push({
            field: `ingredientGroups[${g}].lines[${l}].quantity`,
            message: 'Enter an amount such as 2, 1 1/2 or 1 to 2, or leave it empty.',
          })
      }),
    )
    return [...problems, ...checkFacts(draft)]
  }

  const buildStepGroupsBody = () =>
    draft.stepGroups.map((group) => ({
      group,
      name: toNullIfBlank(group.name),
      steps: group.steps.filter((step) => !isBlank(step.text)),
    }))

  const collectLinkedKeys = () => new Set(draft.stepGroups.flatMap((group) => group.steps.flatMap((step) => step.links.map((link) => link.lineKey))))

  const getLineRef = (line: LineDraft, linked: Set<string>) => (line.id === undefined && linked.has(line.key) ? line.key : null)

  const buildLinkBodies = (step: StepDraft): StepLinkRequest[] => {
    const lines = new Map(draft.ingredientGroups.flatMap((group) => listFilledLines(group)).map((line) => [line.key, line]))
    return step.links.flatMap((link) => {
      const line = lines.get(link.lineKey)
      if (!line) return []
      const at = { start: link.start, length: link.length }
      return [line.id === undefined ? { lineId: null, lineRef: line.key, ...at } : { lineId: line.id, lineRef: null, ...at }]
    })
  }

  function toNewRecipe(): NewRecipe {
    const linked = collectLinkedKeys()
    const keepPhoto = imported?.keepPhoto?.(photo?.isRemoved?.() ?? false)
    return {
      title: draft.title.trim(),
      ingredientGroups: draft.ingredientGroups.map((group) => ({
        name: toNullIfBlank(group.name),
        lines: listFilledLines(group).map((line) => withRef(buildLineBody(line), getLineRef(line, linked))),
      })),
      stepGroups: buildStepGroupsBody().map(({ name, steps }) => ({
        name,
        steps: steps.map((step) => ({ text: step.text, links: buildLinkBodies(step) })),
      })),
      ...buildFactsBody(draft),
      ...(importId === undefined ? {} : { importId }),
      ...(keepPhoto === undefined ? {} : { keepPhoto }),
    }
  }

  function toUpdatedRecipe(): RecipeUpdate {
    const linked = collectLinkedKeys()
    return {
      version,
      title: draft.title.trim(),
      ingredientGroups: draft.ingredientGroups.map((group) =>
        withId(group.id, {
          name: toNullIfBlank(group.name),
          lines: listFilledLines(group).map((line): IngredientLineUpdate => withId(line.id, withRef(buildLineBody(line), getLineRef(line, linked)))),
        }),
      ),
      stepGroups: buildStepGroupsBody().map(({ group, name, steps }) =>
        withId(group.id, { name, steps: steps.map((step) => withId(step.id, { text: step.text, links: buildLinkBodies(step) })) }),
      ),
      ...buildFactsBody(draft),
    }
  }

  function removeNote(note: NoteDraft) {
    change(() => removeFrom(draft.notes, note), note.key)
  }

  /** Moves a note one place; returns where it is now, or null when it cannot move that way. */
  function stepNote(note: NoteDraft, delta: Delta) {
    const at = draft.notes.indexOf(note)
    const to = at + delta
    if (at < 0 || to < 0 || to >= draft.notes.length) return null
    change(() => {
      draft.notes.splice(at, 1)
      draft.notes.splice(to, 0, note)
    }, note.key)
    return to
  }

  /** Adds what was typed or pasted as tags; returns the quiet sentence for what happened. */
  function addTag(typed: string) {
    const result = addTags(draft.tags, typed)
    if (result.added.length > 0) change(() => (draft.tags = result.tags), 'tags')
    return addNotice(result)
  }

  function removeTag(label: string) {
    change(() => (draft.tags = draft.tags.filter((tag) => buildTagKey(tag) !== buildTagKey(label))), 'tags')
    return `Removed tag ${label}.`
  }

  /** The first group only loses its name, and goes when nothing is in it; another joins the group above. */
  function removeHeading<G extends { id?: string; name: string; key: string }, T>(
    kind: { items: (group: G) => T[]; isBlank: (item: T) => boolean },
    groups: G[],
    group: G,
  ): Removal<G> | null {
    return change(() => {
      if (groups.indexOf(group) !== 0) return joinGroupAbove(kind, groups, group)
      group.name = ''
      if (groups.length > 1 && kind.items(group).every(kind.isBlank)) groups.shift()
      return { into: null, moved: 0 }
    }, group.key)
  }

  const markSaved = () => {
    history.clear()
    baseline.value = takeSnapshot()
  }

  function reset(latest: RecipeDetail) {
    Object.assign(draft, toDraft(latest))
    version = latest.version
    markSaved()
  }

  /** Sets what a field holds; more typing in the same field is the same change. */
  function set<T extends object, K extends keyof T & string>(target: T, key: K, value: T[K]) {
    history.type(buildFieldKey(target, key), () => (target[key] = value), (target as { key?: string }).key ?? key)
  }

  return {
    draft,
    dirty,
    ai,
    changes: history.changes,
    change,
    undo,
    isTyping: history.isTyping,
    leave: (target: object, field: string) => history.leave(buildFieldKey(target, field)),
    set,
    setLineText,
    setChip,
    setLineRecipe,
    markChecked,
    addLine,
    addToLastGroup,
    addHeading,
    splitAt,
    discardIfBlank,
    paste,
    removeLine,
    addStep,
    removeStep,
    setStepText,
    getMentionOptions,
    listLinkableLines,
    linkLine,
    linkIngredient,
    unlinkIngredient,
    getLinkLabel,
    moveLine: (line: LineDraft, to: IngredientGroupDraft, index: number) => change(() => moveItem(lineKind, draft.ingredientGroups, line, to, index), line.key),
    stepLine: (line: LineDraft, delta: Delta) => change(() => stepItem(lineKind, draft.ingredientGroups, line, delta), line.key),
    moveIngredientGroup: (group: IngredientGroupDraft, index: number) => change(() => moveGroup(draft.ingredientGroups, group, index), group.key),
    stepIngredientGroup: (group: IngredientGroupDraft, delta: Delta) => change(() => stepGroup(draft.ingredientGroups, group, delta), group.key),
    removeIngredientGroup: (group: IngredientGroupDraft) => removeHeading(lineKind, draft.ingredientGroups, group),
    moveStep: (step: StepDraft, to: StepGroupDraft, index: number) => change(() => moveItem(stepKind, draft.stepGroups, step, to, index), step.key),
    stepStep: (step: StepDraft, delta: Delta) => change(() => stepItem(stepKind, draft.stepGroups, step, delta), step.key),
    moveStepGroup: (group: StepGroupDraft, index: number) => change(() => moveGroup(draft.stepGroups, group, index), group.key),
    stepStepGroup: (group: StepGroupDraft, delta: Delta) => change(() => stepGroup(draft.stepGroups, group, delta), group.key),
    removeStepGroup: (group: StepGroupDraft) => removeHeading(stepKind, draft.stepGroups, group),
    addNote,
    removeNote,
    stepNote,
    addTag,
    removeTag,
    check,
    toNewRecipe,
    toUpdatedRecipe,
    markSaved,
    reset,
  }
}

export type RecipeEditor = ReturnType<typeof createRecipeEditor>
