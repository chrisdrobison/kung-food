import { ref } from 'vue'
import type { Router } from 'vue-router'
import { ApiProblem } from '@/api'
import { focusFirstError } from '@/features/session/focusFirstError'
import type { HeldPhoto } from '../photo/useHeldPhoto'
import { toFailure, saveNewRecipe, sendRecipePhotoChange } from '../recipeSource'
import type { FieldProblem, RecipeCreation, RecipeEditor } from './recipeEditor'
import { type RecipeEditorTarget, ownRecipeTarget } from './recipeEditorTarget'

export interface SaveAlert {
  title: string
  message: string
}

const fieldPattern =
  /^(title|(ingredientGroups|stepGroups)\[\d+\]\.name|ingredientGroups\[\d+\]\.lines\[\d+\]\.(text|quantity|unit|food|note|subRecipeId)|stepGroups\[\d+\]\.steps\[\d+\]|yield|(prep|cook|total)Minutes|notes(\[\d+\])?|tags(\[\d+\])?)$/

/** Maps a refused field to the form's error key: `quantityTo` to the quantity, a link to its step. */
export const toErrorKey = (field: string) =>
  field
    .replace(/\.quantityTo$/, '.quantity')
    .replace(/\.links\[\d+\]\.\w+$/, '')
    .replace(/^yield\.\w+$/, 'yield')

const createUnreachableAlert = (message: string): SaveAlert => ({
  title: 'The recipe was not saved',
  message: `${message} What you typed is still here.`,
})

export function useRecipeSave(
  editor: RecipeEditor,
  recipeId: string | undefined,
  router: Router,
  root: () => HTMLElement | null,
  photo?: HeldPhoto,
  target: RecipeEditorTarget = ownRecipeTarget,
  /** Opens what holds a refused field, so the field is there to focus, and says which row is open. */
  opened: { reveal: (errorKeys: string[]) => void; key: () => string | undefined } = { reveal: () => undefined, key: () => undefined },
  creation?: RecipeCreation,
) {
  let savedId = recipeId
  const working = ref(false)
  const errors = ref<Record<string, string>>({})
  const alert = ref<SaveAlert | null>(null)
  const conflict = ref(false)

  function show(problems: FieldProblem[]) {
    const placed = problems.filter((problem) => fieldPattern.test(toErrorKey(problem.field)))
    errors.value = Object.fromEntries(placed.map((problem) => [toErrorKey(problem.field), problem.message]))
    alert.value = { title: 'The recipe was not saved', message: problems[0]!.message }
    opened.reveal(placed.map((problem) => toErrorKey(problem.field)))
    void focusFirstError(root())
  }

  function handleRefusal(error: unknown) {
    if (
      error instanceof ApiProblem &&
      (error.type === 'urn:kungfood:problem:recipe-invalid' || error.type === 'urn:kungfood:problem:recipe-tag-invalid') &&
      error.field
    ) {
      return show([{ field: error.field, message: error.detail ?? 'This is not valid.' }])
    }
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:recipe-changed') {
      conflict.value = true
      return
    }
    const failure = toFailure(error)
    alert.value =
      failure.kind === 'unreachable'
        ? createUnreachableAlert(failure.message)
        : { title: 'The recipe was not saved', message: failure.message }
  }

  async function sendPhoto(id: string) {
    if (!photo?.pending.value) return true
    try {
      const file = photo.file.value
      await sendRecipePhotoChange(id, file ? { file } : { remove: true })
      photo.clear()
      return true
    } catch (error) {
      alert.value = {
        title: 'The recipe was saved, but the photo was not',
        message: `${toFailure(error).message} Choose a different photo, or press Save recipe to send this one again.`,
      }
      return false
    }
  }

  async function save() {
    alert.value = null
    errors.value = {}
    conflict.value = false
    const photoOnly = savedId !== undefined && photo?.pending.value === true && !editor.dirty.value
    if (!photoOnly) {
      const problems = editor.check(opened.key())
      if (problems.length > 0) return show(problems)
    }

    working.value = true
    try {
      if (!photoOnly) {
        const made = savedId ? undefined : editor.toNewRecipe()
        if (made) creation?.stopReading()
        let saved
        try {
          saved = made ? await saveNewRecipe(made) : await target.save(savedId!, editor.toUpdatedRecipe())
        } catch (error) {
          if (made) creation?.resumeReading()
          return handleRefusal(error)
        }
        savedId = saved.id
        if (made) {
          creation?.notePhotoOutcome(made.keepPhoto === true)
          // The recipe was made without the photo, so there is none to delete.
          if (made.keepPhoto === false && photo?.removal.value) photo.clear()
        }
        if (photo?.pending.value) editor.reset(saved)
        else editor.markSaved()
      }
      if (!(await sendPhoto(savedId!))) return
      await router.replace(target.back(savedId!))
    } finally {
      working.value = false
    }
  }

  async function loadLatest() {
    if (!savedId) return
    alert.value = null
    try {
      const latest = await target.loadLatest(savedId)
      if (latest.fromCache) {
        alert.value = createUnreachableAlert('Could not reach Kung Food to load the latest version.')
        return
      }
      editor.reset(latest.data)
      errors.value = {}
      conflict.value = false
    } catch (error) {
      alert.value = { title: 'Could not load the latest version', message: toFailure(error).message }
    }
  }

  return { working, errors, alert, conflict, save, loadLatest }
}
