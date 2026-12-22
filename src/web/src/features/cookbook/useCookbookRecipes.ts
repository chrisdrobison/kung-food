import { computed, nextTick, ref } from 'vue'
import { ApiProblem, type RecipeListItem } from '@/api'
import { type Delta, moveGroup, moveItem, stepGroup, stepItem } from '@/features/recipe/editor/moves'
import { toFailure } from '@/features/recipe/recipeSource'
import type { SortMove } from '@/ui/sortable'
import { useAppToast } from '@/ui/useAppToast'
import {
  type CookbookLayout,
  LOOSE,
  type SectionIds,
  cloneLayout,
  flatten,
  buildLayout,
  moveToSection,
  buildOrderRequest,
  findSectionId,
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
  reload: async () => loadCookbook(cookbookId),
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
})

interface Place {
  key: string
  name: string
  items: RecipeListItem[]
}

const kind = { items: (place: Place) => place.items, isBlank: () => false }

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
  const initial = buildLayout(first.recipes, first.sections)
  const layout = ref<CookbookLayout>(cloneLayout(initial))
  const recipes = computed(() => flatten(layout.value))
  const saveState = ref<'idle' | 'saving' | 'saved'>('idle')
  const problem = ref<string | null>(null)
  const announcement = ref('')
  const toast = useAppToast()

  let confirmed = cloneLayout(initial)
  let chain: Promise<unknown> = Promise.resolve()
  let epoch = 0
  let waiting = 0

  const ids = computed(() => new Set(recipes.value.map((recipe) => recipe.id)))

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  /** Sends a change after those before it; a refusal drops the ones queued behind. */
  function enqueue(task: () => Promise<void>): Promise<boolean> {
    const mine = epoch
    waiting += 1
    saveState.value = 'saving'
    const run = chain.then(async () => {
      if (mine !== epoch) return false
      try {
        await task()
        return true
      } catch (error) {
        epoch += 1
        await putBack(error)
        return false
      }
    })
    chain = run.finally(() => {
      waiting -= 1
      if (waiting === 0 && saveState.value === 'saving') saveState.value = 'saved'
    })
    return run
  }

  /** Runs a dialog's change in its turn; its refusal goes to the dialog. */
  function runInTurn<T>(task: () => Promise<T>): Promise<T> {
    const run = chain.then(task)
    chain = run.then(
      () => undefined,
      () => undefined,
    )
    return run
  }

  async function readAgain() {
    const state = await operations.reload()
    confirmed = buildLayout(state.recipes, state.sections)
    layout.value = cloneLayout(confirmed)
  }

  /** Shows the text as a new toast, even when the same words were just said. */
  function tell(text: string) {
    problem.value = null
    problem.value = text
  }

  async function reloadWithNotice(text = 'Someone else changed this cookbook, so it was loaded again. Your change was not saved.') {
    await readAgain()
    tell(text)
    saveState.value = 'idle'
  }

  const isRefusedAs = (error: unknown, slug: string) => error instanceof ApiProblem && error.type?.endsWith(slug)

  async function putBack(error: unknown) {
    if (isRefusedAs(error, 'cookbook-order-mismatch')) {
      try {
        await reloadWithNotice()
        return
      } catch {
        // Fall through to the plain message.
      }
    }
    layout.value = cloneLayout(confirmed)
    tell(`The change could not be saved, so the cookbook was put back as it was. ${getFailureMessage(toFailure(error))}`)
    saveState.value = 'idle'
  }

  function reorder(next: CookbookLayout, message: string) {
    problem.value = null
    layout.value = next
    announce(message)
    const order = buildOrderRequest(next)
    void enqueue(async () => {
      await operations.saveOrder(order)
      confirmed = cloneLayout(next)
    })
  }

  const listPlaces = (of: CookbookLayout): Place[] => [
    { key: LOOSE, name: 'No section', items: of.loose },
    ...of.sections.map((section) => ({ key: section.id, name: section.name, items: section.recipes })),
  ]

  const describeRecipePlace = (recipe: RecipeListItem, index: number, count: number, place: Place, sections: boolean) =>
    `${capitaliseFirstLetter(recipe.title)} moved to position ${index + 1} of ${count}${sections ? ` in ${place.name}` : ''}.`

  /** A recipe dropped at an index of a list (by its id: `LOOSE` or a section's) by mouse or touch. */
  function drop(move: SortMove) {
    const next = cloneLayout(layout.value)
    const places = listPlaces(next)
    const recipe = flatten(next).find((r) => r.id === move.id)
    const to = places.find((place) => place.key === move.to)
    const result = recipe && to ? moveItem(kind, places, recipe, to, move.index) : null
    if (recipe && result) reorder(next, describeRecipePlace(recipe, result.index, result.count, result.group, next.sections.length > 0))
  }

  /** A recipe moved one place by keyboard, on into the next list at the end of one. False at the edge, which is announced. */
  function step(id: string, delta: Delta) {
    const next = cloneLayout(layout.value)
    const places = listPlaces(next)
    const recipe = flatten(next).find((r) => r.id === id)
    if (!recipe) return false
    const result = stepItem(kind, places, recipe, delta)
    if (!result) {
      announce(`${capitaliseFirstLetter(recipe.title)} is already ${delta < 0 ? 'first' : 'last'}.`)
      return false
    }
    reorder(next, describeRecipePlace(recipe, result.index, result.count, result.group, next.sections.length > 0))
    return true
  }

  const describeSectionPlace = (title: string, index: number, count: number) => `${capitaliseFirstLetter(title)} moved to position ${index + 1} of ${count}.`

  /** A section dropped at an index among the sections. */
  function dropSection(move: SortMove) {
    const next = cloneLayout(layout.value)
    const section = next.sections.find((s) => s.id === move.id)
    const result = section ? moveGroup(next.sections, section, move.index) : null
    if (section && result) reorder(next, describeSectionPlace(section.name, result.index, result.count))
  }

  function stepSectionBy(id: string, delta: Delta) {
    const next = cloneLayout(layout.value)
    const section = next.sections.find((s) => s.id === id)
    if (!section) return false
    const result = stepGroup(next.sections, section, delta)
    if (!result) {
      announce(`${capitaliseFirstLetter(section.name)} is already ${delta < 0 ? 'first' : 'last'}.`)
      return false
    }
    reorder(next, describeSectionPlace(section.name, result.index, result.count))
    return true
  }

  /** A recipe put at the end of a section, or at the end of those in no section for null. */
  function moveTo(id: string, sectionId: string | null) {
    const recipe = recipes.value.find((r) => r.id === id)
    const next = recipe ? moveToSection(layout.value, id, sectionId) : null
    if (!recipe || !next) return
    const target = next.sections.find((s) => s.id === sectionId)
    reorder(next, target ? `${capitaliseFirstLetter(recipe.title)} moved to ${target.name}.` : `${capitaliseFirstLetter(recipe.title)} moved out of its section.`)
  }

  /** True once the server has taken the recipe out of the cookbook. */
  function remove(id: string) {
    const recipe = recipes.value.find((r) => r.id === id)
    if (!recipe) return Promise.resolve(false)
    problem.value = null
    const removeById = (list: RecipeListItem[]) => list.filter((r) => r.id !== id)
    const dropFrom = (of: CookbookLayout): CookbookLayout => ({
      loose: removeById(of.loose),
      sections: of.sections.map((section) => ({ ...section, recipes: removeById(section.recipes) })),
    })
    return enqueue(async () => {
      await operations.remove(id)
      layout.value = dropFrom(layout.value)
      confirmed = dropFrom(confirmed)
      announce(`${capitaliseFirstLetter(recipe.title)} removed from ${name()}.`)
    })
  }

  /** True once the server has put the recipe at the end of those in no section. A recipe already there is left alone. */
  function add(recipe: RecipeListItem) {
    if (ids.value.has(recipe.id)) return Promise.resolve(true)
    problem.value = null
    return enqueue(async () => {
      await operations.add(recipe.id)
      layout.value = { ...layout.value, loose: [...layout.value.loose, recipe] }
      confirmed = { ...confirmed, loose: [...confirmed.loose, recipe] }
      announce(`${capitaliseFirstLetter(recipe.title)} added to ${name()}.`)
    })
  }

  /** The new section's id; a refusal is thrown for the dialog to show. */
  function addSection(typed: string) {
    return runInTurn(async () => {
      const made = await operations.addSection!(typed)
      const section = { id: made.id, name: made.name, recipes: [] }
      layout.value = { ...layout.value, sections: [...layout.value.sections, section] }
      confirmed = { ...confirmed, sections: [...confirmed.sections, { ...section }] }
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
      layout.value = rename(layout.value)
      confirmed = rename(confirmed)
      problem.value = null
    })
  }

  function removeSection(sectionId: string) {
    return runInTurn(async () => {
      await operations.removeSection!(sectionId)
      const removeSectionFromLayout = (of: CookbookLayout): CookbookLayout => {
        const gone = of.sections.find((section) => section.id === sectionId)
        return {
          loose: [...of.loose, ...(gone?.recipes ?? [])],
          sections: of.sections.filter((section) => section.id !== sectionId),
        }
      }
      layout.value = removeSectionFromLayout(layout.value)
      confirmed = removeSectionFromLayout(confirmed)
      problem.value = null
    })
  }

  /** What the model suggests for the recipes in no section, once the changes already made are saved. Nothing is saved. */
  function suggestSections(): Promise<SectionSuggestion> {
    return chain.then(async () => {
      const sections = await operations.suggestSections!()
      const known = new Set(layout.value.loose.map((recipe) => recipe.id))
      if (sections.some((section) => section.recipeIds.some((id) => !known.has(id)))) await readAgain()
      return { sections, loose: [...layout.value.loose] }
    })
  }

  /** The groups of recipes that look alike, once the changes already made are saved. Nothing is saved. */
  function findDuplicates(): Promise<DuplicatesFound> {
    return chain.then(async () => {
      const groups = await operations.findDuplicates!()
      if (groups.some((group) => group.recipeIds.some((id) => !ids.value.has(id)))) await readAgain()
      return { groups, recipes: [...recipes.value] }
    })
  }

  /** Puts the chosen recipes in sections, all or nothing. A refusal is thrown for the sheet to show, except that the cookbook was changed by someone else. */
  function acceptSections(chosen: SuggestedSection[]): Promise<AcceptedSections> {
    return runInTurn(async () => {
      const before = new Set(layout.value.sections.map((section) => section.id))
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
      const next = buildLayout(flatten(layout.value), sections)
      layout.value = next
      confirmed = cloneLayout(next)
      problem.value = null
      const moved = chosen.reduce((sum, section) => sum + section.recipeIds.length, 0)
      announce(`${formatRecipeCount(moved)} moved into ${chosen.length} ${chosen.length === 1 ? 'section' : 'sections'}.`)
      return { status: 'saved', first: chosen[0]!.sectionId ?? sections.find((section) => !before.has(section.id))!.id }
    })
  }

  /** What the model suggests as tags for the cookbook's recipes, once the changes already made are saved. Nothing is saved. */
  function suggestTags(): Promise<TagSuggestion> {
    return chain.then(async () => {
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
    suggestSections,
    findDuplicates,
    acceptSections,
    suggestTags,
    acceptTags,
    announce,
    sectionOf: (recipeId: string) => findSectionId(layout.value, recipeId),
  }
}
