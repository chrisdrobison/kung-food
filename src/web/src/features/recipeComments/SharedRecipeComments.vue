<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import CommentThread from './CommentThread.vue'
import { loadSharedComments, createSharedCommentSource, type RecipeCommentItem } from './recipeCommentsSource'

const props = defineProps<{ cookbookId: string; recipeId: string; canComment: boolean }>()

const comments = ref<RecipeCommentItem[] | null>(null)
const problem = ref<string | null>(null)
const source = computed(() => createSharedCommentSource(props.cookbookId, props.recipeId))
const shown = computed(() => props.canComment || (comments.value?.length ?? 0) > 0)

onMounted(async () => {
  try {
    comments.value = await loadSharedComments(props.cookbookId, props.recipeId)
  } catch (error) {
    if (props.canComment) problem.value = getFailureMessage(toFailure(error))
  }
})
</script>

<template>
  <section v-if="shown && (comments || problem)" class="mt-8 border-t border-line pt-4" aria-labelledby="recipe-comments-heading" data-shared-recipe-comments>
    <h2 id="recipe-comments-heading" tabindex="-1" class="text-lg font-semibold outline-none">Comments</h2>
    <AppAlert v-if="problem" class="mt-2">{{ problem }}</AppAlert>
    <CommentThread v-if="comments" :comments="comments" :can-comment="canComment" :source="source" heading-id="recipe-comments-heading" />
  </section>
</template>
