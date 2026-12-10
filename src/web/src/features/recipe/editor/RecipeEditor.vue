<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { onBeforeRouteLeave, useRouter } from 'vue-router'
import type { RecipeDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppSortable from '@/ui/AppSortable.vue'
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
import { focusField, useRecipeSave } from './useRecipeSave'

const props = defineProps<{ recipe?: RecipeDetail; imported?: ImportedDraft; heading?: string }>()

const router = useRouter()
const form = ref<HTMLElement | null>(null)
const editor = createRecipeEditor(props.recipe ?? props.imported)
const heldPhoto = useHeldPhoto()
const unsaved = computed(() => editor.dirty.value || heldPhoto.pending.value)
const { working, errors, alert, conflict, confirmProblem, save, loadLatest } = useRecipeSave(editor, props.recipe?.id, router, () => form.value, heldPhoto)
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
  <div class="p-4 md:p-6">
    <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">{{ heading ?? (recipe ? 'Edit recipe' : 'Add a recipe') }}</h1>
    <div class="mt-2 mb-6 h-1 w-12 rounded-full bg-highlight" />

    <div class="sr-only" role="status" aria-live="polite" aria-atomic="true">{{ announcement }}</div>
    <RecipePhotoArea v-if="!imported" :recipe-id="recipe?.id" :title="recipe?.title ?? editor.draft.title" :photo="recipe?.photo" :held="heldPhoto" />
    <div :class="$slots.aside ? 'lg:grid lg:grid-cols-[minmax(0,1fr)_minmax(0,24rem)] lg:items-start lg:gap-8' : ''">
      <form ref="form" class="space-y-6 sm:max-w-2xl" novalidate @submit.prevent="save" @keydown="keydown">
        <AppAlert v-if="alert" :title="alert.title">{{ alert.message }}</AppAlert>
        <AppAlert v-if="conflict" title="Someone else saved this recipe first">
          <p>Your changes were not saved. They are still on this page, and loading the latest version replaces them.</p>
          <AppButton class="mt-2" variant="secondary" label="Load the latest version" @click="loadLatest" />
        </AppAlert>

        <slot name="notice" />

        <AppAlert v-if="editor.ai" tone="caution" title="AI filled in part of this recipe" data-ai-notice>
          {{ aiNotice(editor.ai) }}
        </AppAlert>

        <div class="space-y-2">
          <AppField
            label="Title"
            name="title"
            autocomplete="off"
            required
            :model-value="editor.draft.title"
            :error="errors.title"
            @update:model-value="editor.set(editor.draft, 'title', $event)"
          />
          <AiMark v-if="editor.ai?.title" part="title" :text="aiMarkText(editor.ai, 'title')" />
        </div>

        <YieldAndTimesEditor :editor="editor" :errors="errors" />

        <section class="space-y-3" aria-labelledby="editor-ingredients">
          <h2 id="editor-ingredients" class="text-lg font-semibold">Ingredients</h2>
          <AiMark v-if="editor.ai?.ingredients" part="ingredients" :text="aiMarkText(editor.ai, 'ingredients')" />
          <AppAlert v-if="editor.pasted.value" tone="good">
            <div class="flex flex-wrap items-center gap-2">
              <span>{{ describePaste(editor.pasted.value) }}</span>
              <AppButton variant="quiet" label="Undo" @click="moves.undoPaste" />
            </div>
          </AppAlert>
          <AppSortable kind="ingredient-group" list-id="ingredient-groups" class="space-y-3" @move="moves.ingredients.dropGroup">
            <IngredientGroupEditor
              v-for="(group, index) in editor.draft.ingredientGroups"
              :key="group.key"
              :editor="editor"
              :group="group"
              :index="index"
              :errors="errors"
            />
          </AppSortable>
          <AppButton variant="secondary" label="Add an ingredient group" @click="addIngredientGroup" />
        </section>

        <section class="space-y-3" aria-labelledby="editor-steps">
          <h2 id="editor-steps" class="text-lg font-semibold">Steps</h2>
          <AiMark v-if="editor.ai?.steps" part="steps" :text="aiMarkText(editor.ai, 'steps')" />
          <AppSortable kind="step-group" list-id="step-groups" class="space-y-3" @move="moves.steps.dropGroup">
            <StepGroupEditor
              v-for="(group, index) in editor.draft.stepGroups"
              :key="group.key"
              :editor="editor"
              :group="group"
              :index="index"
              :errors="errors"
            />
          </AppSortable>
          <AppButton variant="secondary" label="Add a step group" @click="addStepGroup" />
        </section>

        <NotesEditor :editor="editor" :errors="errors" />

        <TagsEditor :editor="editor" :errors="errors" />

        <AppCheckbox
          v-if="editor.ai"
          v-model="editor.aiConfirmed.value"
          data-ai-confirm
          :label="aiConfirmLabel"
          :error="confirmProblem"
          describedby="ai-confirm-problem"
        />

        <div class="flex flex-wrap gap-3">
          <AppButton type="submit" label="Save recipe" :loading="working" />
          <AppButton variant="quiet" label="Cancel" :to="recipe ? `/recipes/${recipe.id}` : '/recipes'" />
        </div>
      </form>
      <aside v-if="$slots.aside" class="mt-8 lg:sticky lg:top-4 lg:mt-0"><slot name="aside" /></aside>
    </div>
  </div>
</template>
