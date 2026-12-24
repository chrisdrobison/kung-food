<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { onBeforeRouteLeave, useRouter } from 'vue-router'
import type { RecipeDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { isDragging } from '@/ui/sortable'
import { useErrorToast } from '@/ui/useErrorToast'
import LastCookNote from '../LastCookNote.vue'
import RecipePhotoArea from '../photo/RecipePhotoArea.vue'
import type { CopiedPhoto } from '../photo/recipePhoto'
import { useHeldPhoto, type HeldPhotoState } from '../photo/useHeldPhoto'
import AiMark from './AiMark.vue'
import { formatAiMark } from './aiReview'
import EditorBar from './EditorBar.vue'
import EditorHeader from './EditorHeader.vue'
import IngredientGroupEditor from './IngredientGroupEditor.vue'
import NotesEditor from './NotesEditor.vue'
import StepGroupEditor from './StepGroupEditor.vue'
import { createRecipeEditor, needsCheck, type ImportedDraft, type ListKind, type OpenKind } from './recipeEditor'
import { type RecipeEditorTarget, ownRecipeTarget } from './recipeEditorTarget'
import { formatPlural, provideEditorMoves } from './useEditorMoves'
import { provideOpenItem, type ItemRef } from './useOpenItem'
import { useRecipeSave } from './useRecipeSave'

const props = withDefaults(
  defineProps<{
    recipe?: RecipeDetail
    imported?: ImportedDraft
    target?: RecipeEditorTarget
    /** The picture an import copied from its source. */
    copiedPhoto?: CopiedPhoto | null
    /** The `aside` slot stands as a column beside the recipe. */
    columnOpen?: boolean
  }>(),
  { copiedPhoto: null, target: () => ownRecipeTarget },
)

const router = useRouter()
const root = ref<HTMLElement | null>(null)
const form = ref<HTMLElement | null>(null)

const heldPhoto = useHeldPhoto((apply) => editor.change(apply, 'photo'))
const editor = createRecipeEditor(props.recipe ?? props.imported, {
  capture: () => heldPhoto.capture(),
  restore: (kept) => heldPhoto.restore(kept as HeldPhotoState),
  isSame: (kept) => heldPhoto.isSame(kept as HeldPhotoState),
  isRemoved: () => heldPhoto.removal.value,
})

const creating = !props.recipe && !props.imported
const firstLine = creating ? editor.draft.ingredientGroups[0]?.lines[0] : undefined
const open = provideOpenItem(editor, () => root.value, firstLine ? { kind: 'line', key: firstLine.key } : null)
const { message: announcement, moves, announce } = provideEditorMoves(editor, () => root.value)

/** What holds the field a refusal names, such as `ingredientGroups[0].lines[1].food`. */
function findItemAt(errorKey: string): ItemRef | null {
  const match = /^(ingredientGroups|stepGroups|notes)\[(\d+)\](?:\.(name)|\.(?:lines|steps)\[(\d+)\])?/.exec(errorKey)
  if (!match) return null
  const [, list, at, heading, item] = match
  if (list === 'notes') {
    const note = editor.draft.notes[Number(at)]
    return note ? { kind: 'note', key: note.key } : null
  }
  const ingredient = list === 'ingredientGroups'
  const group = ingredient ? editor.draft.ingredientGroups[Number(at)] : editor.draft.stepGroups[Number(at)]
  if (!group) return null
  if (heading) return { kind: ingredient ? 'ingredient-heading' : 'step-heading', key: group.key }
  const rows: { key: string }[] = 'lines' in group ? group.lines : group.steps
  const row = rows[Number(item)]
  const kind: OpenKind = ingredient ? 'line' : 'step'
  return row ? { kind, key: row.key } : null
}

function reveal(errorKeys: string[]) {
  const found = errorKeys.map(findItemAt).find((item) => item !== null)
  if (!found || open.isOpen(found.key)) return
  open.dismiss()
  open.current.value = found
}

const unsaved = computed(() => editor.dirty.value || heldPhoto.pending.value)
const { working, errors, alert, conflict, save, loadLatest } = useRecipeSave(editor, props.recipe?.id, router, () => form.value, heldPhoto, props.target, {
  reveal,
  key: () => open.current.value?.key,
}, props.imported?.creation)
useErrorToast(
  () => alert.value?.message,
  () => alert.value?.title,
)

/** Focuses the page's heading when what had the focus is gone or switched off. */
function keepFocus() {
  const focused = document.activeElement
  if (!root.value?.contains(focused) || focused?.matches(':disabled')) root.value?.querySelector<HTMLElement>('[data-page-heading]')?.focus()
}

/** Saves, then puts the focus back where it was when the locked page took it and the editor stays open. */
async function saveAndKeepFocus() {
  const focused = document.activeElement as HTMLElement
  const inEditor = root.value?.contains(focused)
  await save()
  await nextTick()
  if (!inEditor || !document.activeElement?.contains(root.value)) return
  focused.focus()
  keepFocus()
}

async function reload() {
  open.dismiss()
  await loadLatest()
  await nextTick()
  keepFocus()
}

const exists = (key: string) =>
  [...editor.draft.ingredientGroups, ...editor.draft.stepGroups].some(
    (group) => group.key === key || ('lines' in group ? group.lines : group.steps).some((item) => item.key === key),
  ) || editor.draft.notes.some((note) => note.key === key)

/** What shows a change: a row by its key, else the field by its name. */
const findChanged = (target: string) =>
  root.value?.querySelector(`[data-item="${target}"]`) ?? root.value?.querySelector(`[name="${target === 'makes' ? 'yield' : target}"]`)

async function undo() {
  const current = open.current.value
  const result = editor.undo(current?.key)
  if (!result) return
  if (current && !exists(current.key)) open.current.value = null
  errors.value = {}
  await nextTick()
  if (result.target) findChanged(result.target)?.scrollIntoView?.({ block: 'nearest' })
  const left = editor.changes.value
  keepFocus()
  announce(`Undone. ${left === 0 ? 'No changes' : formatPlural(left, 'change')} left.`)
}

/** Ctrl or Cmd with Z, unless the browser's own undo of the typing in a field comes first. */
function onKeydown(event: KeyboardEvent) {
  const asksUndo = event.key.toLowerCase() === 'z' && (event.ctrlKey || event.metaKey) && !event.shiftKey && !event.altKey
  const target = event.target as HTMLInputElement
  if (!asksUndo || target.closest?.('[role="dialog"]')) return
  const typing = target.matches?.('input, textarea') && (editor.isTyping() || (target.name === 'tags' && target.value !== ''))
  if (typing) return
  event.preventDefault()
  if (!isDragging() && !working.value) void undo()
}

const leaveQuestion = 'Leave without saving? What you changed here will be lost.'

onBeforeRouteLeave(() => !unsaved.value || window.confirm(leaveQuestion))

const warnBeforeUnload = (event: BeforeUnloadEvent) => {
  if (!unsaved.value) return
  event.preventDefault()
  event.returnValue = ''
}
onMounted(() => {
  window.addEventListener('beforeunload', warnBeforeUnload)
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => {
  window.removeEventListener('beforeunload', warnBeforeUnload)
  window.removeEventListener('keydown', onKeydown)
})

const addItem = (list: ListKind) => open.openNew(list === 'ingredient' ? 'line' : 'step', () => editor.addToLastGroup(list).key)

function addHeading(list: ListKind) {
  open.dismiss()
  return open.openItem(list === 'ingredient' ? 'ingredient-heading' : 'step-heading', editor.addHeading(list).key)
}

const listToCheck = computed(() => editor.draft.ingredientGroups.flatMap((group) => group.lines).filter(needsCheck))

const originalsToCheck = computed(() => listToCheck.value.map((line) => line.imported!.original))

function goToFirstToCheck() {
  const row = root.value?.querySelector<HTMLElement>(`[data-item="${listToCheck.value[0]!.key}"] :is([data-row], input)`)
  row?.scrollIntoView?.({ block: 'center' })
  row?.focus()
}

const source = computed(() => {
  if (!props.imported) return ''
  const from = props.imported.from?.text ?? ''
  const filled = editor.ai && !editor.ai.scan ? 'AI filled in part of this recipe.' : ''
  return `${from} ${filled}`.trim()
})

const pictured = computed(() => !props.imported && props.target.own)
const hint = computed(() => (props.recipe || props.imported ? 'Click anything to change it' : undefined))
</script>

<template>
  <div ref="root" data-recipe-editor>
    <div class="sr-only" role="status" aria-live="polite" aria-atomic="true" data-editor-announcement>{{ announcement }}</div>
    <form ref="form" class="@container" novalidate @submit.prevent="saveAndKeepFocus">
      <EditorBar
        :title="recipe ? 'Edit recipe' : 'New recipe'"
        :hint="hint"
        :changes="editor.changes.value"
        :back="recipe ? target.back(recipe.id) : '/recipes'"
        :working="working"
        @undo="undo"
      />

      <div :inert="working || undefined" :class="columnOpen ? 'grid grid-cols-[minmax(0,1fr)_22rem] items-start' : ''">
        <div class="min-w-0">
          <div class="px-4 pt-3 empty:hidden md:px-6 xl:px-10" :class="imported ? 'space-y-4 xl:pt-6' : 'space-y-3'">
            <AppAlert v-if="conflict" title="Someone else saved this recipe first">
              <p>Your changes are still here; loading the latest version replaces them.</p>
              <AppButton class="mt-2" variant="secondary" label="Load the latest version" @click="reload" />
            </AppAlert>
            <p v-if="target.notice" class="text-ink-muted" data-editor-notice>{{ target.notice }}</p>
            <p v-if="source || listToCheck.length > 0" class="font-semibold text-(--kf-caution-ink)" data-import-source>
              <AppIcon :name="editor.ai ? 'lucide:sparkles' : (imported?.from?.icon ?? 'lucide:link')" class="mr-1.5 inline size-4 align-[-0.125em]" aria-hidden="true" />
              <span v-if="source">{{ source }}{{ ' ' }}</span>
              <button v-if="listToCheck.length > 0" type="button" class="kf-focus-host -my-3 inline-block py-3 font-semibold underline" data-lines-to-check @click="goToFirstToCheck">
                {{ formatPlural(listToCheck.length, 'line') }} to check.
              </button>
            </p>
            <slot name="notice" />
          </div>

          <EditorHeader
            :editor="editor"
            :errors="errors"
            :tagged="target.own"
            :tinted="!imported"
            :bringable="creating && target.own"
          >
            <template v-if="imported" #above>
              <RecipePhotoArea :title="editor.draft.title" :copied="copiedPhoto" :held="heldPhoto" />
            </template>
            <template v-if="pictured" #picture>
              <RecipePhotoArea class="flex-1" :recipe-id="recipe?.id" :title="recipe?.title ?? editor.draft.title" :photo="recipe?.photo" :held="heldPhoto" />
            </template>
          </EditorHeader>

          <div
            class="grid gap-x-13 gap-y-8 px-4 py-6 md:px-6 xl:px-10 @min-[860px]:items-start"
            :class="[imported ? '' : 'lg:px-4', columnOpen ? '' : '@min-[860px]:grid-cols-[minmax(0,26rem)_minmax(0,1fr)]']"
          >
            <section aria-labelledby="editor-ingredients" data-editor-list="ingredient">
              <h2 id="editor-ingredients" class="mb-3 text-[1.75rem] font-extrabold">Ingredients</h2>
              <AiMark v-if="editor.ai?.ingredients" class="mb-2" part="ingredients" :text="formatAiMark(editor.ai)" />
              <LastCookNote :cook-log="recipe?.cookLog" />
              <AppSortable kind="ingredient-group" list-id="ingredient-groups" @move="moves.ingredients.dropGroup">
                <IngredientGroupEditor
                  v-for="(group, index) in editor.draft.ingredientGroups"
                  :key="group.key"
                  :editor="editor"
                  :group="group"
                  :index="index"
                  :errors="errors"
                  :linking="target.own && !imported ? { recipeId: recipe?.id } : undefined"
                />
              </AppSortable>
              <div class="-ml-(--kf-px) flex flex-wrap gap-x-3">
                <AppButton class="text-primary" variant="quiet" icon="lucide:plus" label="Add an ingredient" name="add-ingredient" data-add @click="addItem('ingredient')" />
                <AppButton class="text-primary" variant="quiet" icon="lucide:heading" label="Add a heading" aria-label="Add a heading to ingredients" @click="addHeading('ingredient')" />
              </div>
            </section>

            <div class="space-y-8">
              <section aria-labelledby="editor-steps" data-editor-list="step">
                <h2 id="editor-steps" class="mb-3 text-[1.75rem] font-extrabold">Instructions</h2>
                <AiMark v-if="editor.ai?.steps" class="mb-2" part="steps" :text="formatAiMark(editor.ai)" />
                <AppSortable kind="step-group" list-id="step-groups" @move="moves.steps.dropGroup">
                  <StepGroupEditor
                    v-for="(group, index) in editor.draft.stepGroups"
                    :key="group.key"
                    :editor="editor"
                    :group="group"
                    :index="index"
                    :errors="errors"
                  />
                </AppSortable>
                <div class="-ml-(--kf-px) flex flex-wrap gap-x-3">
                  <AppButton class="text-primary" variant="quiet" icon="lucide:plus" label="Add a step" name="add-step" data-add @click="addItem('step')" />
                  <AppButton class="text-primary" variant="quiet" icon="lucide:heading" label="Add a heading" aria-label="Add a heading to instructions" @click="addHeading('step')" />
                </div>
              </section>

              <NotesEditor :editor="editor" :errors="errors" />
            </div>
          </div>
        </div>
        <div v-if="$slots.aside" :class="columnOpen ? 'self-stretch border-l border-line bg-surface' : 'contents'">
          <slot name="aside" :to-check="originalsToCheck" />
        </div>
      </div>
    </form>
  </div>
</template>

<style>
[data-recipe-editor] :is(input, textarea, select, button, [role='checkbox']) {
  scroll-margin-top: 5rem;
}
</style>
