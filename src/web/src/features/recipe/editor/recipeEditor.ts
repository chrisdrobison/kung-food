import { computed, reactive, ref, shallowRef } from 'vue'
import type { IngredientLineDetail, NewIngredientLine, NewRecipe, RecipeDetail, StepLinkRequest, IngredientLineUpdate, RecipeUpdate } from '@/api'
import { parseIngredientLine } from '@/kitchen'
import { relink, replaceMention, type LinkSpan } from './linkSpans'
import { filterMentionOptions, type Mention, type MentionOption } from '@/ui/mention'
import type { AiReview } from './aiReview'
import { isTrailingBlank, moveGroup, moveItem, removeGroup, stepGroup, stepItem, type Delta } from './moves'
import { readPastedBlock } from './pastedBlock'
import { toAmount, formatAmount, fromFraction, readAmountText, toFraction } from './quantityText'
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
  imported?: { original: string; unsure: boolean; doubtful?: boolean; suggestedByAi?: boolean; pasted?: boolean; file?: boolean }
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
  /** What to send as `keepPhoto`: the member's choice for a copied photo they can see, undefined when the import has none. Read when saving. */
  keepPhoto?: () => boolean | undefined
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

export const createBlankIngredientGroup = (): IngredientGroupDraft => ({ key: createKey(), name: '', lines: [createBlankLine()] })
export const createBlankStep = (): StepDraft => ({ key: createKey(), text: '', links: [] })
export const createBlankStepGroup = (): StepGroupDraft => ({ key: createKey(), name: '', steps: [createBlankStep()] })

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
  ingredientGroups: [createBlankIngredientGroup()],
  stepGroups: [createBlankStepGroup()],
  ...createBlankFacts(),
})

const isBlank = (text: string) => text.trim() === ''

const buildSnapshot = (draft: RecipeDraft) =>
  JSON.stringify(
    {
      ...draft,
      ingredientGroups: draft.ingredientGroups.map((g) => ({ ...g, lines: g.lines.filter((l) => !isBlank(l.text)) })),
      stepGroups: draft.stepGroups.map((g) => ({ ...g, steps: g.steps.filter((x) => !isBlank(x.text)) })),
      notes: listFilledNotes(draft.notes),
    },
    (name, value: unknown) => (name === 'key' || name === 'replaced' ? undefined : value),
  )

const toNullIfBlank = (text: string) => text.trim() || null

function buildLineBody(line: LineDraft): NewIngredientLine {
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

export function createRecipeEditor(source?: RecipeDetail | ImportedDraft) {
  const imported = source && 'draft' in source ? source : undefined
  const detail = source && !imported ? (source as RecipeDetail) : undefined
  const importId = imported?.importId
  const ai = imported?.ai
  const draft = reactive<RecipeDraft>(imported ? imported.draft : detail ? toDraft(detail) : createBlankDraft())
  const baseline = ref(buildSnapshot(draft))
  let version: RecipeDetail['version'] | null = detail?.version ?? null

  const dirty = computed(() => buildSnapshot(draft) !== baseline.value)

  const pasteRecord = shallowRef<PasteRecord | null>(null)
  const pasted = computed(() => pasteRecord.value?.summary ?? null)
  const untouchedSincePaste = ref(false)
  const pastedIsFresh = computed(() => pasteRecord.value !== null && untouchedSincePaste.value)

  function recordTypingSincePaste() {
    untouchedSincePaste.value = false
  }

  function setLineText(line: LineDraft, text: string) {
    recordTypingSincePaste()
    readText(line, text)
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

  function setChip(line: LineDraft, chip: ChipName, value: string) {
    recordTypingSincePaste()
    line.chips[chip] = value
    if (line.imported && chip !== 'note') line.imported.doubtful = false
    line.corrected = true
    line.replaced = false
  }

  function setLineRecipe(line: LineDraft, subRecipe: SubRecipe | null) {
    recordTypingSincePaste()
    if (subRecipe) line.subRecipe = { id: subRecipe.id, title: subRecipe.title }
    else delete line.subRecipe
  }

  /** Drops the links to lines the recipe no longer has, so a step keeps its text and loses the link. */
  function pruneLinks() {
    const present = new Set(draft.ingredientGroups.flatMap((group) => listFilledLines(group)).map((line) => line.key))
    for (const group of draft.stepGroups)
      for (const step of group.steps) {
        const kept = step.links.filter((link) => present.has(link.lineKey))
        if (kept.length !== step.links.length) step.links = kept
      }
  }

  function removeLine(group: IngredientGroupDraft, line: LineDraft) {
    removeFrom(group.lines, line)
    pruneLinks()
  }

  function setStepText(step: StepDraft, text: string) {
    step.links = relink(step.links, step.text, text)
    step.text = text
  }

  function listLinkableLines(): (MentionOption & { lineKey: string })[] {
    return draft.ingredientGroups
      .flatMap((group) => listFilledLines(group))
      .map((line) => ({ id: line.key, lineKey: line.key, label: getLineLabel(line), detail: line.text.trim() }))
  }

  function getMentionOptions(mention: Mention) {
    return filterMentionOptions(listLinkableLines(), mention.query)
  }

  /** Replaces the `@query` with the line's name and links the inserted text; returns where the caret goes. */
  function linkLine(step: StepDraft, mention: Mention, lineKey: string) {
    const target = listLinkableLines().find((option) => option.lineKey === lineKey)
    if (!target) return null
    const replaced = replaceMention(step.text, mention, target.label, step.links)
    step.text = replaced.text
    step.links = [...replaced.links, { lineKey, ...replaced.inserted }].sort((a, b) => a.start - b.start)
    return replaced.caret
  }

  function removeLink(step: StepDraft, link: LinkSpan) {
    removeFrom(step.links, link)
  }

  function getLinkLabel(link: LinkSpan) {
    const line = draft.ingredientGroups.flatMap((group) => group.lines).find((candidate) => candidate.key === link.lineKey)
    return line ? getLineLabel(line) : ''
  }

  function addLine(group: IngredientGroupDraft) {
    const line = createBlankLine()
    group.lines.push(line)
    return group.lines[group.lines.length - 1]!
  }

  const removeFrom = <T>(items: T[], item: T) => {
    const at = items.indexOf(item)
    if (at >= 0) items.splice(at, 1)
  }

  function addIngredientGroup() {
    draft.ingredientGroups.push(createBlankIngredientGroup())
    return draft.ingredientGroups[draft.ingredientGroups.length - 1]!
  }

  function addStep(group: StepGroupDraft) {
    group.steps.push(createBlankStep())
    return group.steps[group.steps.length - 1]!
  }

  function addStepGroup() {
    draft.stepGroups.push(createBlankStepGroup())
    return draft.stepGroups[draft.stepGroups.length - 1]!
  }

  function paste(group: IngredientGroupDraft, line: LineDraft, text: string): PasteSummary | null {
    const block = readPastedBlock(text)
    const at = group.lines.indexOf(line)
    if (block.rows < 2 || at < 0) return null

    const record: PasteRecord = { summary: { lines: 0, groups: 0 }, lineKeys: new Set(), groupKeys: new Set() }
    const buildPastedLine = (text: string) => {
      const created = createBlankLine()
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
        group.lines.splice(at + 1, 0, ...rest.map(buildPastedLine))
      } else {
        group.lines.splice(at, 0, ...block.lines.map(buildPastedLine))
      }
    }

    const created = block.groups.map(({ name, lines }) => {
      const key = createKey()
      record.groupKeys.add(key)
      return { key, name, lines: [...lines.map(buildPastedLine), createBlankLine()] }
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
      Object.assign(reused, createBlankLine(), { key: reused.key, id: reused.id })
    }
    pruneLinks()
    return record.summary
  }

  function pruneBlanks() {
    for (const group of draft.ingredientGroups) group.lines = group.lines.filter((line) => !isBlank(line.text))
    for (const group of draft.stepGroups) group.steps = group.steps.filter((step) => !isBlank(step.text))
    draft.notes = listFilledNotes(draft.notes)
    const isEmptyNew = <G extends { id?: string; name: string }>(group: G, count: number) =>
      group.id === undefined && isBlank(group.name) && count === 0
    const keep = <G extends { id?: string; name: string }>(groups: G[], count: (group: G) => number) => {
      const kept = groups.filter((group) => !isEmptyNew(group, count(group)))
      return kept.length > 0 ? kept : groups.slice(0, 1)
    }
    draft.ingredientGroups = keep(draft.ingredientGroups, (group) => group.lines.length)
    draft.stepGroups = keep(draft.stepGroups, (group) => group.steps.length)
    pruneLinks()
    for (const group of draft.ingredientGroups) group.lines.push(createBlankLine())
    for (const group of draft.stepGroups) group.steps.push(createBlankStep())
  }

  /** Drops what is blank, then names what stops a save. Nothing is sent while this returns a problem. */
  function check(): FieldProblem[] {
    pasteRecord.value = null
    pruneBlanks()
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
    const keepPhoto = imported?.keepPhoto?.()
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

  function addNote() {
    const note: NoteDraft = { key: createNoteKey(), text: '' }
    draft.notes.push(note)
    return draft.notes[draft.notes.length - 1]!
  }

  function removeNote(note: NoteDraft) {
    removeFrom(draft.notes, note)
  }

  /** Moves a note one place; returns where it is now, or null when it cannot move that way. */
  function stepNote(note: NoteDraft, delta: Delta) {
    const at = draft.notes.indexOf(note)
    const to = at + delta
    if (at < 0 || to < 0 || to >= draft.notes.length) return null
    draft.notes.splice(at, 1)
    draft.notes.splice(to, 0, note)
    return to
  }

  /** Adds what was typed or pasted as tags; returns the quiet sentence for what happened. */
  function addTag(typed: string) {
    const result = addTags(draft.tags, typed)
    if (result.added.length > 0) {
      recordTypingSincePaste()
      draft.tags = result.tags
    }
    return addNotice(result)
  }

  function removeTag(label: string) {
    recordTypingSincePaste()
    draft.tags = draft.tags.filter((tag) => buildTagKey(tag) !== buildTagKey(label))
    return `Removed tag ${label}.`
  }

  const canRemoveIngredientGroup = computed(() => draft.ingredientGroups.length > 1)
  const canRemoveStepGroup = computed(() => draft.stepGroups.length > 1)

  const markSaved = () => {
    pasteRecord.value = null
    baseline.value = buildSnapshot(draft)
  }

  function reset(latest: RecipeDetail) {
    pasteRecord.value = null
    Object.assign(draft, toDraft(latest))
    version = latest.version
    markSaved()
  }

  function set<T extends object, K extends keyof T>(target: T, key: K, value: T[K]) {
    recordTypingSincePaste()
    target[key] = value
  }

  return {
    draft,
    dirty,
    ai,
    set,
    setLineText,
    setChip,
    setLineRecipe,
    addLine,
    paste,
    undoPaste,
    pasted,
    pastedIsFresh,
    removeLine,
    addIngredientGroup,
    addStep,
    setStepText,
    getMentionOptions,
    listLinkableLines,
    linkLine,
    removeLink,
    getLinkLabel,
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
    addNote,
    removeNote,
    stepNote,
    addTag,
    removeTag,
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
