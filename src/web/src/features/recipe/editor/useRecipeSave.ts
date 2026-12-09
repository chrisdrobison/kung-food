import { nextTick, ref } from 'vue'
import type { Router } from 'vue-router'
import { ApiProblem } from '@/api'
import { focusFirstError } from '@/features/session/focusFirstError'
import { failureOf, loadRecipe, saveNewRecipe, saveRecipeChanges } from '../recipeSource'
import { aiConfirmMissing } from './aiReview'
import type { FieldProblem, RecipeEditor } from './recipeEditor'

export interface SaveAlert {
  title: string
  message: string
}

const fieldPattern =
  /^(title|(ingredientGroups|stepGroups)\[\d+\]\.name|ingredientGroups\[\d+\]\.lines\[\d+\]\.(text|quantity|unit|food|note)|stepGroups\[\d+\]\.steps\[\d+\]|yield\.(amount|amountTo|unit)|(prep|cook|total)Minutes|notes(\[\d+\])?)$/

// The quantity chip holds the whole amount, so an error on its high end belongs there.
// A refused link belongs to the step's text, which it points into.
export const errorKey = (field: string) => field.replace(/\.quantityTo$/, '.quantity').replace(/\.links\[\d+\]\.\w+$/, '')

export async function focusField(root: HTMLElement | null | undefined, field: string) {
  await nextTick()
  root?.querySelector<HTMLElement>(`[name="${field}"]`)?.focus()
}

const unreachable = (message: string): SaveAlert => ({
  title: 'The recipe was not saved',
  message: `${message} What you typed is still here.`,
})

export function useRecipeSave(editor: RecipeEditor, recipeId: string | undefined, router: Router, root: () => HTMLElement | null) {
  const working = ref(false)
  const errors = ref<Record<string, string>>({})
  const alert = ref<SaveAlert | null>(null)
  const conflict = ref(false)
  const confirmProblem = ref<string>()

  async function askForConfirmation() {
    confirmProblem.value = aiConfirmMissing
    await nextTick()
    root()?.querySelector<HTMLElement>('[data-ai-confirm] [role="checkbox"]')?.focus()
  }

  function show(problems: FieldProblem[]) {
    const placed = problems.filter((problem) => fieldPattern.test(errorKey(problem.field)))
    errors.value = Object.fromEntries(placed.map((problem) => [errorKey(problem.field), problem.message]))
    alert.value = { title: 'The recipe was not saved', message: problems[0]!.message }
    void focusFirstError(root())
  }

  function refused(error: unknown) {
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:recipe-invalid' && error.field) {
      return show([{ field: error.field, message: error.detail ?? 'This is not valid.' }])
    }
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:recipe-changed') {
      conflict.value = true
      return
    }
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:import-needs-ai-review') {
      void askForConfirmation()
      return
    }
    const failure = failureOf(error)
    alert.value =
      failure.kind === 'unreachable'
        ? unreachable(failure.message)
        : { title: 'The recipe was not saved', message: failure.message }
  }

  async function save() {
    alert.value = null
    errors.value = {}
    conflict.value = false
    confirmProblem.value = undefined
    if (editor.ai && !editor.aiConfirmed.value) return askForConfirmation()
    const problems = editor.check()
    if (problems.length > 0) return show(problems)

    working.value = true
    try {
      const saved = recipeId
        ? await saveRecipeChanges(recipeId, editor.toUpdatedRecipe())
        : await saveNewRecipe(editor.toNewRecipe())
      editor.markSaved()
      await router.replace({ name: 'recipe', params: { recipeId: saved.id } })
    } catch (error) {
      refused(error)
    } finally {
      working.value = false
    }
  }

  async function loadLatest() {
    if (!recipeId) return
    alert.value = null
    try {
      const latest = await loadRecipe(recipeId)
      if (latest.fromCache) {
        alert.value = unreachable('Could not reach Kung Food to load the latest version.')
        return
      }
      editor.reset(latest.data)
      errors.value = {}
      conflict.value = false
    } catch (error) {
      alert.value = { title: 'Could not load the latest version', message: failureOf(error).message }
    }
  }

  return { working, errors, alert, conflict, confirmProblem, save, loadLatest }
}
