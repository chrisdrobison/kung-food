<script setup lang="ts">
import { computed } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { readOnlyRefusal } from '@/features/cookbookSharing/sharingText'
import { createSharedRecipeTarget } from '@/features/cookbookSharing/sharedRecipeTarget'
import { useSharedCookbookRead, useSharedRecipeDetailRead } from '@/features/cookbookSharing/useSharedCookbooks'
import RecipeEditor from '@/features/recipe/editor/RecipeEditor.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const props = defineProps<{ cookbookId: string; recipeId: string }>()

const book = useSharedCookbookRead(props.cookbookId)
const recipe = useSharedRecipeDetailRead(props.cookbookId, props.recipeId)

const failed = computed(() => book.status.value === 'failed' || recipe.status.value === 'failed')
const failure = computed(() => (book.status.value === 'failed' ? book.failure.value : recipe.failure.value))
const notFound = computed(() => failure.value?.kind === 'notFound')
const readOnly = computed(() => book.status.value === 'ready' && book.data.value?.role !== 'Editor')
const ready = computed(() => book.status.value === 'ready' && recipe.status.value === 'ready' && book.data.value && recipe.data.value)
const retry = () => {
  void book.retry()
  void recipe.retry()
}
</script>

<template>
  <RecipeEditor v-if="ready && !readOnly" :recipe="recipe.data.value!" :target="createSharedRecipeTarget(cookbookId, book.data.value!.householdName)" />
  <div v-else class="p-4 md:p-6">
    <h1 v-if="notFound" class="text-title font-semibold" data-shared-not-found>Recipe not found</h1>
    <p v-else-if="readOnly" data-shared-read-only>{{ readOnlyRefusal }}</p>
    <p v-else-if="!failed" class="text-ink-muted">Loading the recipe…</p>
    <div v-else class="space-y-3 sm:max-w-xl">
      <AppAlert title="Could not open the recipe for editing">{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <AppButton v-if="readOnly || failed" class="mt-3" variant="quiet" label="Back" :to="`/cookbooks/shared/${cookbookId}`" />
  </div>
</template>
