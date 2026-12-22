<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { onBeforeRouteLeave, useRouter } from 'vue-router'
import type { RecipeDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import RecipePhotoArea from '../photo/RecipePhotoArea.vue'
import { useHeldPhoto } from '../photo/useHeldPhoto'
import AiMark from './AiMark.vue'
import { aiConfirmLabel, aiMarkText, aiNotice } from './aiReview'
import IngredientGroupEditor from './IngredientGroupEditor.vue'
import NotesEditor from './NotesEditor.vue'
import StepGroupEditor from './StepGroupEditor.vue'
import TagsEditor from './TagsEditor.vue'
import YieldAndTimesEditor from './YieldAndTimesEditor.vue'
import { createRecipeEditor, type ImportedDraft } from './recipeEditor'
import { describePaste, provideEditorMoves } from './useEditorMoves'
import { type RecipeEditorTarget, ownRecipeTarget } from './recipeEditorTarget'
import { focusField, useRecipeSave } from './useRecipeSave'

const props = withDefaults(defineProps<{ recipe?: RecipeDetail; imported?: ImportedDraft; heading?: string; target?: RecipeEditorTarget }>(), {
  target: () => ownRecipeTarget,
})

const router = useRouter()
const form = ref<HTMLElement | null>(null)
const editor = createRecipeEditor(props.recipe ?? props.imported)
const heldPhoto = useHeldPhoto()
const unsaved = computed(() => editor.dirty.value || heldPhoto.pending.value)
const { working, errors, alert, conflict, confirmProblem, save, loadLatest } = useRecipeSave(editor, props.recipe?.id, router, () => form.value, heldPhoto, props.target)
useErrorToast(
  () => alert.value?.message,
  () => alert.value?.title,
)
const { message: announcement, moves } = provideEditorMoves(editor, () => form.value)

const leaveQuestion = 'Leave without saving? What you changed here will be lost.'

onBeforeRouteLeave(() => !unsaved.value || window.confirm(leaveQuestion))

const warnBeforeUnload = (event: BeforeUnloadEvent) => {
  if (!unsaved.value) return
  event.preventDefault()
  event.returnValue = ''
}
onMounted(() => window.addEventListener('beforeunload', warnBeforeUnload))
onBeforeUnmount(() => window.removeEventListener('beforeunload', warnBeforeUnload))

function keydown(event: KeyboardEvent) {
  const undo = event.key.toLowerCase() === 'z' && (event.ctrlKey || event.metaKey) && !event.shiftKey && !event.altKey
  if (!undo || !editor.pastedIsFresh.value) return
  event.preventDefault()
  moves.undoPaste()
}

function addIngredientGroup() {
  const group = editor.addIngredientGroup()
  const at = editor.draft.ingredientGroups.indexOf(group)
  return focusField(form.value, `ingredientGroups[${at}].name`)
}

function addStepGroup() {
  const group = editor.addStepGroup()
  const at = editor.draft.stepGroups.indexOf(group)
  return focusField(form.value, `stepGroups[${at}].name`)
}
</script>

<template>
  <div class="p-4 md:p-6" data-recipe-editor>
    <div class="sr-only" role="status" aria-live="polite" aria-atomic="true">{{ announcement }}</div>
    <div :class="$slots.aside ? 'lg:grid lg:grid-cols-[minmax(0,1fr)_minmax(0,24rem)] lg:items-start lg:gap-8' : ''">
      <form ref="form" class="@container space-y-5" novalidate @submit.prevent="save" @keydown="keydown">
        <div class="sticky top-0 z-10 -mx-4 flex items-center justify-between gap-3 border-b border-line bg-ground px-4 py-2 md:-mx-6 md:px-6" data-editor-bar>
          <h1 data-page-heading tabindex="-1" class="min-w-0 text-base font-semibold break-words outline-none sm:text-2xl">{{ heading ?? (recipe ? 'Edit recipe' : 'Add a recipe') }}</h1>
          <div class="flex shrink-0 items-center gap-2">
            <AppButton variant="quiet" label="Cancel" :to="recipe ? target.back(recipe.id) : '/recipes'" />
            <AppButton type="submit" aria-label="Save recipe" :loading="working">
              <span class="sm:hidden" aria-hidden="true">Save</span><span class="max-sm:hidden">Save recipe</span>
            </AppButton>
          </div>
        </div>

        <AppAlert v-if="conflict" title="Someone else saved this recipe first">
          <p>Your changes are still here; loading the latest version replaces them.</p>
          <AppButton class="mt-2" variant="secondary" label="Load the latest version" @click="loadLatest" />
        </AppAlert>

        <p v-if="target.notice" class="text-ink-muted" data-editor-notice>{{ target.notice }}</p>
        <slot name="notice" />

        <AppAlert v-if="editor.ai" tone="caution" title="AI filled in part of this recipe" data-ai-notice>
          {{ aiNotice(editor.ai) }}
        </AppAlert>

        <div
          class="grid items-start gap-x-3 gap-y-3 sm:gap-x-4"
          :class="imported || !target.own ? 'grid-cols-1' : 'grid-cols-[5.5rem_minmax(0,1fr)] sm:grid-cols-[8.25rem_minmax(0,1fr)]'"
        >
          <RecipePhotoArea
            v-if="!imported && target.own"
            class="row-start-1 sm:row-span-3"
            :recipe-id="recipe?.id"
            :title="recipe?.title ?? editor.draft.title"
            :photo="recipe?.photo"
            :held="heldPhoto"
          />
          <div :class="imported || !target.own ? '' : 'min-w-0 max-sm:col-start-2 max-sm:row-start-1'">
            <AppField
              label="Title"
              name="title"
              autocomplete="off"
              required
              :model-value="editor.draft.title"
              :error="errors.title"
              @update:model-value="editor.set(editor.draft, 'title', $event)"
            />
            <AiMark v-if="editor.ai?.title" class="mt-1" part="title" :text="aiMarkText(editor.ai)" />
          </div>
          <div :class="imported || !target.own ? '' : 'col-span-2 sm:col-span-1 sm:col-start-2'">
            <YieldAndTimesEditor :editor="editor" :errors="errors" />
          </div>
          <div v-if="target.own" :class="imported ? '' : 'col-span-2 sm:col-span-1 sm:col-start-2'">
            <TagsEditor :editor="editor" :errors="errors" />
          </div>
        </div>

        <div class="grid gap-6 @min-[860px]:grid-cols-2 @min-[860px]:items-start">
          <section class="space-y-2" aria-labelledby="editor-ingredients">
            <h2 id="editor-ingredients" class="text-lg font-semibold">Ingredients</h2>
            <AiMark v-if="editor.ai?.ingredients" part="ingredients" :text="aiMarkText(editor.ai)" />
            <AppAlert v-if="editor.pasted.value" tone="good">
              <div class="flex flex-wrap items-center gap-2">
                <span>{{ describePaste(editor.pasted.value) }}</span>
                <AppButton variant="quiet" label="Undo" @click="moves.undoPaste" />
              </div>
            </AppAlert>
            <AppSortable kind="ingredient-group" list-id="ingredient-groups" class="space-y-4" @move="moves.ingredients.dropGroup">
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
            <AppButton variant="secondary" label="Add a group" aria-label="Add a group to ingredients" @click="addIngredientGroup" />
          </section>

          <div class="space-y-6">
            <section class="space-y-2" aria-labelledby="editor-steps">
              <div class="flex items-center gap-1">
                <h2 id="editor-steps" class="text-lg font-semibold">Steps</h2>
                <AppInfo label="About linking ingredients"><p>Type @ to link an ingredient</p></AppInfo>
              </div>
              <AiMark v-if="editor.ai?.steps" part="steps" :text="aiMarkText(editor.ai)" />
              <AppSortable kind="step-group" list-id="step-groups" class="space-y-4" @move="moves.steps.dropGroup">
                <StepGroupEditor
                  v-for="(group, index) in editor.draft.stepGroups"
                  :key="group.key"
                  :editor="editor"
                  :group="group"
                  :index="index"
                  :errors="errors"
                />
              </AppSortable>
              <AppButton variant="secondary" label="Add a group" aria-label="Add a group to steps" @click="addStepGroup" />
            </section>

            <NotesEditor :editor="editor" :errors="errors" />
          </div>
        </div>

        <AppCheckbox
          v-if="editor.ai"
          v-model="editor.aiConfirmed.value"
          data-ai-confirm
          :label="aiConfirmLabel"
          :error="confirmProblem"
          describedby="ai-confirm-problem"
        />
      </form>
      <aside v-if="$slots.aside" class="mt-8 lg:sticky lg:top-4 lg:mt-0"><slot name="aside" /></aside>
    </div>
  </div>
</template>

<style>
[data-recipe-editor] :is(input, textarea, select, button, [role='checkbox']) {
  scroll-margin-top: 5rem;
}
</style>
