<script setup lang="ts">
import CommentComposer from './CommentComposer.vue'
import CommentList from './CommentList.vue'
import { useCommentThread } from './useCommentThread'
import type { CommentSource, RecipeCommentItem } from './recipeCommentsSource'

/** One cookbook's comments on a recipe, drawn in the page. */
const props = defineProps<{
  comments: RecipeCommentItem[]
  canComment: boolean
  source: CommentSource
  /** The element that names this thread: focus goes there when the last comment under it is deleted. */
  headingId: string
}>()

const thread = useCommentThread(() => props.source, props.comments)
const findHeading = () => document.getElementById(props.headingId)
</script>

<template>
  <div data-recipe-comments>
    <CommentList :thread="thread" :find-fallback="findHeading" />
    <CommentComposer v-if="canComment" class="mt-3" :thread="thread" />
  </div>
</template>
