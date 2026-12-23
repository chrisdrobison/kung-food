<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import SharedRecipeView from '@/features/cookbookSharing/SharedRecipeView.vue'
import { useSharedCookbookRead, useSharedRecipeRead } from '@/features/cookbookSharing/useSharedCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { cookbookId, recipeId } = useRoute().params
const book = useSharedCookbookRead(String(cookbookId))
const recipe = useSharedRecipeRead(String(cookbookId), String(recipeId))

const failure = computed(() => (book.status.value === 'failed' ? book.failure.value : recipe.failure.value))
const failed = computed(() => book.status.value === 'failed' || recipe.status.value === 'failed')
const notFound = computed(() => failure.value?.kind === 'notFound')
const retry = () => {
  void book.retry()
  void recipe.retry()
}
</script>

<template>
  <SharedRecipeView v-if="book.status.value === 'ready' && book.data.value && recipe.status.value === 'ready' && recipe.data.value" :key="recipe.data.value.id" :recipe="recipe.data.value" :cookbook="book.data.value" />
  <div v-else class="p-4 md:p-6">
    <p v-if="!failed" class="text-ink-muted">Loading the recipe…</p>
    <h1 v-else-if="notFound" class="text-title font-semibold" data-shared-not-found>Recipe not found</h1>
    <div v-else class="space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load this recipe">{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <AppButton v-if="failed" class="mt-3" variant="quiet" label="All cookbooks" to="/cookbooks" />
  </div>
</template>
