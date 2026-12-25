import { computed, getCurrentScope, nextTick, onScopeDispose, ref } from 'vue'
import { ApiProblem, type RecipeListItem } from '@/api'
import { type Delta, type GroupPlacement, type ItemPlacement, moveGroup, moveItem, stepGroup, stepItem } from '@/features/recipe/editor/moves'
import { toFailure } from '@/features/recipe/recipeSource'
import { announceRecipesChanged } from '@/features/recipe/recipesChange'
import type { SortMove } from '@/ui/sortable'
import { useAppToast } from '@/ui/useAppToast'
import {
  type CookbookLayout,
  type CookbookSection,
  LOOSE,
  type SectionIds,
  cloneLayout,
  flatten,
  buildLayout,
  moveToSection,
  buildOrderRequest,
  findSectionId,
  findNeighbours,
  findRecipeSpot,
  placeRecipeAt,
  placeSectionAt,
} from './cookbookLayout'
import {
  type DuplicateGroup,
  type AcceptedTag,
  type SuggestedSection,
  type SuggestedTag,
  addRecipeTo,
  addSectionTo,
  addSuggestedSectionsTo,
  addSuggestedTagsTo,
  getFailureMessage,
  findDuplicatesIn,
  loadCookbook,
  formatRecipeCount,
  removeRecipeFrom,
  removeSectionFrom,
  renameSectionOf,
  saveOrder,
  setCoverOf,
  setDifferentIn,
  suggestSectionsFor,
  suggestTagsFor,
} from './cookbookSource'

const capitaliseFirstLetter = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

export interface CookbookState {
  recipes: RecipeListItem[]
  sections: SectionIds[]
}

export interface CookbookRecipeOperations {
  reload: () => Promise<CookbookState>
  saveOrder: (order: ReturnType<typeof buildOrderRequest>) => Promise<void>
  remove: (recipeId: string) => Promise<void>
  add: (recipeId: string) => Promise<void>
  /** Only the household that has the cookbook makes, renames and removes sections. */
  addSection?: (name: string) => Promise<SectionIds>
  renameSection?: (sectionId: string, name: string) => Promise<SectionIds>
  removeSection?: (sectionId: string) => Promise<void>
  suggestSections?: () => Promise<SuggestedSection[]>
  findDuplicates?: () => Promise<DuplicateGroup[]>
  /** Answers the cookbook's sections as they are after the change. */
  addSuggestedSections?: (sections: SuggestedSection[]) => Promise<SectionIds[]>
  suggestTags?: () => Promise<SuggestedTag[]>
  addSuggestedTags?: (tags: AcceptedTag[]) => Promise<void>
  setCover?: (recipeId: string) => Promise<void>
  setDifferent?: (recipeIds: string[], different: boolean) => Promise<void>
}

/** What came of accepting suggested sections: saved, with the first section touched, or the cookbook was loaded again. */
export type AcceptedSections = { status: 'saved'; first: string } | { status: 'reloaded' }

/** What came of accepting suggested tags: saved, or the cookbook was loaded again. */
export type AcceptedTags = { status: 'saved' } | { status: 'reloaded' }

export interface TagSuggestion {
  tags: SuggestedTag[]
}

export interface DuplicatesFound {
  groups: DuplicateGroup[]
  /** The cookbook's recipes when the answer came, which the groups name. */
  recipes: RecipeListItem[]
}

export interface SectionSuggestion {
  sections: SuggestedSection[]
  /** The recipes in no section when the model was asked. */
  loose: RecipeListItem[]
}

/** The household's own cookbook: the calls the cookbook page makes. */
export const createOwnCookbookOperations = (cookbookId: string): CookbookRecipeOperations => ({
  reload: async () => {
    const state = await loadCookbook(cookbookId)
    // What was read may differ from what the household's list of cookbooks shows, so that is read again too.
    announceRecipesChanged()
    return state
  },
  saveOrder: (order) => saveOrder(cookbookId, order),
  remove: (recipeId) => removeRecipeFrom(cookbookId, recipeId),
  add: (recipeId) => addRecipeTo(cookbookId, recipeId),
  addSection: (name) => addSectionTo(cookbookId, name),
  renameSection: (sectionId, name) => renameSectionOf(cookbookId, sectionId, name),
  removeSection: (sectionId) => removeSectionFrom(cookbookId, sectionId),
  suggestSections: () => suggestSectionsFor(cookbookId),
  findDuplicates: () => findDuplicatesIn(cookbookId),
  addSuggestedSections: (sections) => addSuggestedSectionsTo(cookbookId, sections),
  suggestTags: () => suggestTagsFor(cookbookId),
  addSuggestedTags: (tags) => addSuggestedTagsTo(cookbookId, tags),
  setCover: (recipeId) => setCoverOf(cookbookId, recipeId),
  setDifferent: (recipeIds, different) => setDifferentIn(cookbookId, recipeIds, different),
})

interface Place {
  key: string
  name: string
  items: RecipeListItem[]
}

const kind = { items: (place: Place) => place.items, isBlank: () => false }

/** For each cookbook on screen, how to read it again: an Undo can be pressed after the page it came from was left. */
const onScreen = new Map<string, () => Promise<void>>()

/** For each cookbook with requests under way, when the last one queued has settled: the queue outlives the page. */
const queues = new Map<string, Promise<unknown>>()

/** Runs the task once everything already queued for the cookbook has settled. */
const runAfterQueued = <T>(cookbookId: string, task: () => Promise<T>): Promise<T> => (queues.get(cookbookId) ?? Promise.resolve()).then(task)

/** Queues the task for the cookbook, so that whatever is queued later waits for it. */
function queueForCookbook<T>(cookbookId: string, task: () => Promise<T>): Promise<T> {
  const run = runAfterQueued(cookbookId, task)
  const settled = run.then(
    () => undefined,
    () => undefined,
  )
  queues.set(cookbookId, settled)
  void settled.then(() => {
    if (queues.get(cookbookId) === settled) queues.delete(cookbookId)
  })
  return run
}

/** A change of order, made on whatever the cookbook holds when it is applied. Null when it no longer applies. */
type OrderChange = (layout: CookbookLayout) => CookbookLayout | null

/**
 * The recipes of one cookbook in its order, in the sections it has. A change shows at once and is sent in turn; a refused one
 * puts the cookbook back as the server last had it and says so.
 */
export function useCookbookRecipes(
  cookbookId: string,
  name: () => string,
  first: CookbookState,
  operations: CookbookRecipeOperations = createOwnCookbookOperations(cookbookId),
) {
  /** The cookbook as the server has it. */
  let confirmed = buildLayout(first.recipes, first.sections)
  /** The changes of order not yet answered. */
  let pending: OrderChange[] = []
  const layout = ref<CookbookLayout>(cloneLayout(confirmed))
  const recipes = computed(() => flatten(layout.value))
  const saveState = ref<'idle' | 'saving' | 'saved'>('idle')
  const problem = ref<string | null>(null)
  const announcement = ref('')
  const toast = useAppToast()

  let epoch = 0
  let waiting = 0

  const ids = computed(() => new Set(recipes.value.map((recipe) => recipe.id)))

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  /** Shows what the server has with the changes of order still waiting made on it. */
  function showLayout() {
    layout.value = pending.reduce((shown, change) => change(shown) ?? shown, cloneLayout(confirmed))
  }

  function setConfirmed(next: CookbookLayout) {
    confirmed = next
    showLayout()
  }

  /** Sends a change after those before it; a refusal drops the ones queued behind. */
  function enqueue(task: () => Promise<void>): Promise<boolean> {
    const mine = epoch
    waiting += 1
    saveState.value = 'saving'
    const run = queueForCookbook(cookbookId, async () => {
      if (mine !== epoch) return false
      try {
        await task()
        return true
      } catch (error) {
        epoch += 1
        pending = []
        await putBack(error)
        return false
      }
    })
    void run.finally(() => {
      waiting -= 1
      if (waiting === 0 && saveState.value === 'saving') saveState.value = 'saved'
    })
    return run
  }

  /** Runs a dialog's change in its turn; its refusal goes to the dialog. */
  const runInTurn = <T>(task: () => Promise<T>) => queueForCookbook(cookbookId, task)

  async function readAgain() {
    const state = await operations.reload()
    setConfirmed(buildLayout(state.recipes, state.sections))
  }

  onScreen.set(cookbookId, readAgain)
  if (getCurrentScope())
    onScopeDispose(() => {
      if (onScreen.get(cookbookId) === readAgain) onScreen.delete(cookbookId)
    })
  // A page left a moment ago may still be saving, so what this one was given can be out of date.
  if (queues.has(cookbookId)) void runInTurn(readAgain).catch(() => undefined)

  /** Has the page that shows the cookbook now read it again, when that is not this one. */
  async function refreshNewerPage() {
    const read = onScreen.get(cookbookId)
    if (read && read !== readAgain) await read().catch(() => undefined)
  }

  /** Shows the text as a new toast, even when the same words were just said. */
  function tell(text: string) {
    problem.value = null
    problem.value = text
  }

  async function reloadWithNotice(text = 'This cookbook changed, so it was loaded again. Your change was not saved.') {
    await readAgain()
    tell(text)
    saveState.value = 'idle'
  }

  const isRefusedAs = (error: unknown, slug: string) => error instanceof ApiProblem && error.type?.endsWith(slug)

  async function putBack(error: unknown) {
    const refused = isRefusedAs(error, 'cookbook-order-mismatch') || isRefusedAs(error, 'no-such-recipe')
    // With no answer the change may or may not have been saved, so only reading the cookbook again tells.
    const unanswered = toFailure(error).kind === 'unreachable'
    if (refused || unanswered) {
      try {
        await reloadWithNotice(unanswered ? 'The connection dropped, so the cookbook was loaded again. Check your last change.' : undefined)
        return
      } catch {
        // Fall through to the plain message.
      }
    }
    showLayout()
    tell(`The change could not be saved, so the cookbook was put back as it was. ${getFailureMessage(toFailure(error))}`)
    saveState.value = 'idle'
  }

  /** Shows the change at once and, in its turn, sends the order it makes of the cookbook as it is then. */
  function reorder(change: OrderChange, message: string) {
    problem.value = null
    pending.push(change)
    showLayout()
    announce(message)
    void enqueue(async () => {
      const next = change(cloneLayout(confirmed))
      if (next) await operations.saveOrder(buildOrderRequest(next))
      pending = pending.filter((other) => other !== change)
      setConfirmed(next ?? confirmed)
    })
  }

  const listPlaces = (of: CookbookLayout): Place[] => [
    { key: LOOSE, name: 'No section', items: of.loose },
    ...of.sections.map((section) => ({ key: section.id, name: section.name, items: section.recipes })),
  ]

  const describeRecipePlace = (recipe: RecipeListItem, index: number, count: number, place: Place, sections: boolean) =>
    `${capitaliseFirstLetter(recipe.title)} moved to position ${index + 1} of ${count}${sections ? ` in ${place.name}` : ''}.`

  /**
   * Makes the move on what is shown, and keeps where that put the recipe rather than how far it went, so that it lands
   * there after other changes too.
   */
  function reorderRecipe(id: string, move: (places: Place[], recipe: RecipeListItem) => ItemPlacement<Place> | null) {
    const next = cloneLayout(layout.value)
    const recipe = flatten(next).find((r) => r.id === id)
    const placed = recipe ? move(listPlaces(next), recipe) : null
    if (!recipe || !placed) return false
    const spot = findRecipeSpot(layout.value, next, id)
    reorder((of) => placeRecipeAt(of, id, spot), describeRecipePlace(recipe, placed.index, placed.count, placed.group, next.sections.length > 0))
    return true
  }

  function reorderSection(id: string, move: (sections: CookbookSection[], section: CookbookSection) => GroupPlacement | null) {
    const next = cloneLayout(layout.value)
    const section = next.sections.find((s) => s.id === id)
    const placed = section ? move(next.sections, section) : null
    if (!section || !placed) return false
    const spot = findNeighbours(next.sections, id)
    reorder((of) => placeSectionAt(of, id, spot), describeSectionPlace(section.name, placed.index, placed.count))
    return true
  }

  const describeSectionPlace = (title: string, index: number, count: number) => `${capitaliseFirstLetter(title)} moved to position ${index + 1} of ${count}.`

  /** A recipe dropped at an index of a list (by its id: `LOOSE` or a section's) by mouse or touch. */
  function drop(move: SortMove) {
    reorderRecipe(move.id, (places, recipe) => {
      const to = places.find((place) => place.key === move.to)
      return to ? moveItem(kind, places, recipe, to, move.index) : null
    })
  }

  /** A recipe moved one place by keyboard, on into the next list at the end of one. False at the edge, which is announced. */
  function step(id: string, delta: Delta) {
    if (reorderRecipe(id, (places, recipe) => stepItem(kind, places, recipe, delta))) return true
    const recipe = recipes.value.find((r) => r.id === id)
    if (recipe) announce(`${capitaliseFirstLetter(recipe.title)} is already ${delta < 0 ? 'first' : 'last'}.`)
    return false
  }

  /** A section dropped at an index among the sections. */
  function dropSection(move: SortMove) {
    reorderSection(move.id, (sections, section) => moveGroup(sections, section, move.index))
  }

  function stepSectionBy(id: string, delta: Delta) {
    if (reorderSection(id, (sections, section) => stepGroup(sections, section, delta))) return true
    const section = layout.value.sections.find((s) => s.id === id)
    if (section) announce(`${capitaliseFirstLetter(section.name)} is already ${delta < 0 ? 'first' : 'last'}.`)
    return false
  }

  /** A recipe put at the end of a section, or at the end of those in no section for null. */
  function moveTo(id: string, sectionId: string | null) {
    const recipe = recipes.value.find((r) => r.id === id)
    const change: OrderChange = (of) => moveToSection(of, id, sectionId)
    const next = change(layout.value)
    if (!recipe || !next) return
    const target = next.sections.find((s) => s.id === sectionId)
    reorder(change, target ? `${capitaliseFirstLetter(recipe.title)} moved to ${target.name}.` : `${capitaliseFirstLetter(recipe.title)} moved out of its section.`)
  }

  const removeById = (list: RecipeListItem[], id: string) => list.filter((r) => r.id !== id)
  const dropRecipe = (of: CookbookLayout, id: string): CookbookLayout => ({
    loose: removeById(of.loose, id),
    sections: of.sections.map((section) => ({ ...section, recipes: removeById(section.recipes, id) })),
  })

  /** Takes the recipe out in its turn, and tells `left` where it was. */
  function sendRemoval(id: string, left: (sectionId: string | null, index: number) => void) {
    problem.value = null
    return enqueue(async () => {
      await operations.remove(id)
      const section = findSectionId(confirmed, id)
      const index = (section?.recipes ?? confirmed.loose).findIndex((r) => r.id === id)
      // Past the end of any list when the server's cookbook did not have it, so that Undo puts it last.
      left(section?.id ?? null, index < 0 ? Number.MAX_SAFE_INTEGER : index)
      setConfirmed(dropRecipe(confirmed, id))
    })
  }

  /** The recipes and sections whose removal is under way, so a second press sends nothing. */
  const removing = new Set<string>()

  async function removeOnce(id: string, send: () => Promise<boolean>) {
    if (removing.has(id)) return false
    removing.add(id)
    try {
      return await send()
    } finally {
      removing.delete(id)
    }
  }

  /** True once the server has taken the recipe out of the cookbook. */
  async function remove(id: string) {
    const recipe = recipes.value.find((r) => r.id === id)
    if (!recipe) return false
    const removed = await removeOnce(id, () => sendRemoval(id, () => undefined))
    if (removed) announce(`${capitaliseFirstLetter(recipe.title)} removed from ${name()}.`)
    return removed
  }

  /** Takes the recipe out and offers Undo, which puts it back in its section and place. True once it is out. */
  async function takeOut(id: string) {
    const recipe = recipes.value.find((r) => r.id === id)
    if (!recipe) return false
    let was = { sectionId: null as string | null, index: 0 }
    const removed = await removeOnce(id, () => sendRemoval(id, (sectionId, index) => (was = { sectionId, index })))
    if (removed) toast.offerUndo(`${capitaliseFirstLetter(recipe.title)} is out of ${name()}.`, () => restoreRecipe(recipe, was))
    return removed
  }

  /** Saves the order that puts something back, or reads the cookbook again and answers with what to say. */
  async function saveRestored(next: CookbookLayout, halfway: string): Promise<string | null> {
    try {
      await operations.saveOrder(buildOrderRequest(next))
    } catch (error) {
      await readAgain().catch(() => undefined)
      return isRefusedAs(error, 'cookbook-order-mismatch')
        ? `The cookbook changed, so it was loaded again. ${halfway}`
        : `${halfway} ${getFailureMessage(toFailure(error))}`
    }
    setConfirmed(next)
    return null
  }

  /** Runs an Undo in its turn, and has the page now on screen read the result before its own queued changes run. */
  const undoInTurn = (undo: () => Promise<string | null>) =>
    runInTurn(async () => {
      try {
        return await undo()
      } finally {
        await refreshNewerPage()
      }
    })

  /** Adds the recipe to those in no section, unless the cookbook already holds it. */
  function appendRecipe(recipe: RecipeListItem) {
    if (!flatten(confirmed).some((r) => r.id === recipe.id)) setConfirmed({ ...confirmed, loose: [...confirmed.loose, recipe] })
  }

  function appendSection(section: CookbookSection) {
    setConfirmed({ ...confirmed, sections: [...confirmed.sections, section] })
  }

  /** Puts the recipe back into the cookbook as the server has it now. A recipe already back is left where it is. */
  const restoreRecipe = (recipe: RecipeListItem, was: { sectionId: string | null; index: number }) =>
    undoInTurn(async () => {
      const title = capitaliseFirstLetter(recipe.title)
      try {
        await readAgain()
        if (ids.value.has(recipe.id)) return null
        await operations.add(recipe.id)
      } catch (error) {
        return `${title} could not be put back. ${getFailureMessage(toFailure(error))}`
      }
      appendRecipe(recipe)
      const next = dropRecipe(cloneLayout(confirmed), recipe.id)
      const section = next.sections.find((s) => s.id === was.sectionId)
      const list = section?.recipes ?? next.loose
      const sectionGone = was.sectionId !== null && !section
      list.splice(sectionGone ? list.length : was.index, 0, recipe)
      return saveRestored(next, `${title} is back, but not in its place.`)
    })

  /** True once the server has put the recipe at the end of those in no section. A recipe already there is left alone. */
  function add(recipe: RecipeListItem) {
    if (ids.value.has(recipe.id)) return Promise.resolve(true)
    problem.value = null
    return enqueue(async () => {
      await operations.add(recipe.id)
      appendRecipe(recipe)
      announce(`${capitaliseFirstLetter(recipe.title)} added to ${name()}.`)
    })
  }

  /** The new section's id; a refusal is thrown for the dialog to show. */
  function addSection(typed: string) {
    return runInTurn(async () => {
      const made = await operations.addSection!(typed)
      const section = { id: made.id, name: made.name, recipes: [] }
      appendSection(section)
      problem.value = null
      announce(`${made.name} added.`)
      return made.id
    })
  }

  function renameSection(sectionId: string, typed: string) {
    return runInTurn(async () => {
      const renamed = await operations.renameSection!(sectionId, typed)
      const rename = (of: CookbookLayout): CookbookLayout => ({
        ...of,
        sections: of.sections.map((section) => (section.id === sectionId ? { ...section, name: renamed.name } : section)),
      })
      setConfirmed(rename(confirmed))
      problem.value = null
    })
  }

  /** Removes the section, keeping its recipes, and offers Undo, which brings back the section, its place and its recipes. */
  async function removeSection(sectionId: string) {
    if (!layout.value.sections.some((section) => section.id === sectionId)) return false
    let was = { name: '', at: 0, recipeIds: [] as string[] }
    problem.value = null
    const send = () => enqueue(async () => {
      await operations.removeSection!(sectionId)
      const at = confirmed.sections.findIndex((section) => section.id === sectionId)
      const gone = confirmed.sections[at]
      if (gone) was = { name: gone.name, at, recipeIds: gone.recipes.map((recipe) => recipe.id) }
      const removeSectionFromLayout = (of: CookbookLayout): CookbookLayout => ({
        loose: [...of.loose, ...(of.sections.find((section) => section.id === sectionId)?.recipes ?? [])],
        sections: of.sections.filter((section) => section.id !== sectionId),
      })
      setConfirmed(removeSectionFromLayout(confirmed))
    })
    const removed = await removeOnce(sectionId, send)
    if (removed) toast.offerUndo(`“${was.name}” was removed.`, () => restoreSection(was))
    return removed
  }

  const restoreSection = (was: { name: string; at: number; recipeIds: string[] }) =>
    undoInTurn(async () => {
      let made: SectionIds
      try {
        await readAgain()
        made = await operations.addSection!(was.name)
      } catch (error) {
        return `“${was.name}” could not be put back. ${getFailureMessage(toFailure(error))}`
      }
      const empty = { id: made.id, name: made.name, recipes: [] as RecipeListItem[] }
      appendSection({ ...empty, recipes: [] })
      const next = cloneLayout(confirmed)
      const back = was.recipeIds.flatMap((id) => next.loose.find((recipe) => recipe.id === id) ?? [])
      next.loose = next.loose.filter((recipe) => !back.includes(recipe))
      next.sections = next.sections.filter((section) => section.id !== made.id)
      next.sections.splice(was.at, 0, { ...empty, recipes: back })
      return saveRestored(next, `“${was.name}” is back, but not in its place.`)
    })

  /** Puts the recipe's picture on the cookbook's cover. */
  function setCover(id: string) {
    const recipe = recipes.value.find((r) => r.id === id)
    problem.value = null
    return enqueue(async () => {
      await operations.setCover!(id)
      if (recipe) announce(`${capitaliseFirstLetter(recipe.title)} is on the cover.`)
    })
  }

  /** Remembers, or forgets, that these recipes are not the same dish. A refusal is thrown. */
  const setDifferent = (recipeIds: string[], different: boolean) => runInTurn(() => operations.setDifferent!(recipeIds, different))

  /** What the model suggests for the recipes in no section, once the changes already made are saved. Nothing is saved. */
  function suggestSections(): Promise<SectionSuggestion> {
    return runAfterQueued(cookbookId, async () => {
      const sections = await operations.suggestSections!()
      const known = new Set(layout.value.loose.map((recipe) => recipe.id))
      if (sections.some((section) => section.recipeIds.some((id) => !known.has(id)))) await readAgain()
      return { sections, loose: [...layout.value.loose] }
    })
  }

  /** The groups of recipes that look alike, once the changes already made are saved. Nothing is saved. */
  function findDuplicates(): Promise<DuplicatesFound> {
    return runAfterQueued(cookbookId, async () => {
      const groups = await operations.findDuplicates!()
      if (groups.some((group) => group.recipeIds.some((id) => !ids.value.has(id)))) await readAgain()
      return { groups, recipes: [...recipes.value] }
    })
  }

  /** Puts the chosen recipes in sections, all or nothing. A refusal is thrown for the sheet to show, except that the cookbook changed. */
  function acceptSections(chosen: SuggestedSection[]): Promise<AcceptedSections> {
    return runInTurn(async () => {
      const before = new Set(confirmed.sections.map((section) => section.id))
      let sections: SectionIds[]
      try {
        sections = await operations.addSuggestedSections!(chosen)
      } catch (error) {
        if (isRefusedAs(error, 'cookbook-sections-mismatch')) {
          try {
            await reloadWithNotice()
            return { status: 'reloaded' }
          } catch {
            // Show the refusal in the sheet instead.
          }
        }
        throw error
      }
      setConfirmed(buildLayout(flatten(confirmed), sections))
      problem.value = null
      const moved = chosen.reduce((sum, section) => sum + section.recipeIds.length, 0)
      announce(`${formatRecipeCount(moved)} moved into ${chosen.length} ${chosen.length === 1 ? 'section' : 'sections'}.`)
      return { status: 'saved', first: chosen[0]!.sectionId ?? sections.find((section) => !before.has(section.id))!.id }
    })
  }

  /** What the model suggests as tags for the cookbook's recipes, once the changes already made are saved. Nothing is saved. */
  function suggestTags(): Promise<TagSuggestion> {
    return runAfterQueued(cookbookId, async () => {
      const tags = await operations.suggestTags!()
      if (tags.some((tag) => tag.recipes.some((recipe) => !ids.value.has(recipe.id)))) await readAgain()
      return { tags }
    })
  }

  /** Puts the chosen tags on recipes and reads the cookbook's recipes again. A refusal is thrown for the sheet to show, except that the cookbook changed. */
  function acceptTags(chosen: AcceptedTag[]): Promise<AcceptedTags> {
    return runInTurn(async () => {
      try {
        await operations.addSuggestedTags!(chosen)
      } catch (error) {
        if (isRefusedAs(error, 'cookbook-tags-mismatch')) {
          try {
            await reloadWithNotice('The cookbook changed. Ask again.')
            return { status: 'reloaded' }
          } catch {
            // Show the refusal in the sheet instead.
          }
        }
        throw error
      }
      await readAgain()
      problem.value = null
      toast.say('Tags added.')
      return { status: 'saved' }
    })
  }

  return {
    layout,
    recipes,
    ids,
    saveState,
    problem,
    announcement,
    drop,
    step,
    dropSection,
    stepSection: stepSectionBy,
    moveTo,
    remove,
    add,
    addSection,
    renameSection,
    removeSection,
    takeOut,
    setCover,
    setDifferent,
    readAgain,
    suggestSections,
    findDuplicates,
    acceptSections,
    suggestTags,
    acceptTags,
    announce,
    sectionOf: (recipeId: string) => findSectionId(layout.value, recipeId),
  }
}
