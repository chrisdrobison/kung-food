import { computed, nextTick, ref, watch, type Ref } from 'vue'
import type { RecipeListItem } from '@/api'
import type { CookbookLayout, CookbookSection } from './cookbookLayout'

interface RecipePanelPage {
  /** The page's root, which the cards are found under. */
  root: Ref<HTMLElement | null>
  open: Ref<boolean>
  layout: Ref<CookbookLayout>
  recipes: Ref<RecipeListItem[]>
  sectionOf: (recipeId: string) => CookbookSection | null | undefined
  /** From this width the panel stands beside the page. */
  beside: Ref<boolean>
  /** Where focus goes when the panel closes and no card is left to take it. */
  findFallback: () => HTMLElement | null | undefined
}

/** True when focus has gone nowhere, or is still in the panel holding this element. Focus moved elsewhere is left there. */
export function isFocusLost(panelContent?: string) {
  const active = document.activeElement
  return !active || active === document.body || (!!panelContent && !!active.closest('[role="dialog"]')?.querySelector(panelContent))
}

/** Which recipe a cookbook's side panel is about, keeping its card in view and giving focus back to it. */
export function useRecipePanelOfCookbook({ root, open, layout, recipes, sectionOf, beside, findFallback }: RecipePanelPage) {
  const findInPage = (selector: string) => root.value?.querySelector<HTMLElement>(selector)
  const findRecipeButton = (id: string) => findInPage(`[data-recipe-id="${id}"] [data-recipe-menu]`)

  /** The recipe the panel is about, kept while it closes. */
  const shownId = ref<string | null>(null)
  let neighbourId: string | null = null
  const shownRecipe = computed<RecipeListItem | null>(() => recipes.value.find((recipe) => recipe.id === shownId.value) ?? null)
  const lastShown = ref<{ id: string; title: string } | null>(null)
  watch(shownRecipe, (recipe) => {
    if (recipe) lastShown.value = recipe
    else if (open.value) open.value = false
  })

  const shownSection = computed(() => (shownId.value ? sectionOf(shownId.value) : null))
  const shownList = computed(() => shownSection.value?.recipes ?? layout.value.loose)
  const shownAt = computed(() => shownList.value.findIndex((recipe) => recipe.id === shownId.value))

  function openOn(id: string) {
    shownId.value = id
    lastShown.value = shownRecipe.value
    open.value = true
  }

  async function keepCardInView() {
    if (!beside.value || !open.value) return
    await nextTick()
    findInPage(`[data-recipe-id="${shownId.value}"]`)?.scrollIntoView?.({ block: 'nearest' })
  }
  /** The recipe the panel is open on and where it is; the view follows the card only when this changes. */
  const shownSpot = computed(() => {
    if (!open.value) return null
    const sectionAt = layout.value.sections.findIndex((section) => section.id === shownSection.value?.id)
    return [shownId.value, shownSection.value?.id, sectionAt, shownAt.value].join(' ')
  })
  watch(shownSpot, keepCardInView)

  const isMarked = (id: string) => beside.value && open.value && shownId.value === id

  const focusAfterClose = () =>
    (shownId.value ? findRecipeButton(shownId.value) : null) ?? (neighbourId ? findRecipeButton(neighbourId) : null) ?? findFallback()

  /** Keeps which card takes the focus once this recipe is gone, and answers it. */
  function rememberNeighbour(id: string) {
    const at = recipes.value.findIndex((recipe) => recipe.id === id)
    neighbourId = (recipes.value[at + 1] ?? recipes.value[at - 1])?.id ?? null
    return neighbourId
  }

  return { shownId, shownRecipe, lastShown, shownSection, shownList, shownAt, openOn, isMarked, focusAfterClose, findRecipeButton, rememberNeighbour }
}
