<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { RecipeCopiedFrom } from './recipeModel'

defineProps<{ copiedFrom?: RecipeCopiedFrom }>()
</script>

<template>
  <p v-if="copiedFrom" class="break-words text-ink-muted" data-recipe-copied-from>
    Copied from
    <RouterLink :to="{ name: 'shared-recipe', params: { cookbookId: copiedFrom.cookbookId, recipeId: copiedFrom.recipeId } }" class="inline-flex min-h-(--kf-hit) items-center underline" data-recipe-copied-from-link>{{ copiedFrom.householdName }}</RouterLink>
  </p>
</template>
