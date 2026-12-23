<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { RecipeCookbook } from './cookbookSource'

defineProps<{ cookbooks: readonly RecipeCookbook[] }>()
</script>

<template>
  <p v-if="cookbooks.length > 0" class="min-w-0 text-[0.9375rem] break-words text-ink-muted" data-recipe-cookbook-links>
    <template v-for="(cookbook, at) in cookbooks" :key="cookbook.id">
      <RouterLink :to="`/cookbooks/${cookbook.id}`" class="inline-flex min-h-(--kf-hit) items-center font-semibold [overflow-wrap:anywhere] text-primary underline" data-recipe-cookbook-link>{{ cookbook.name }}</RouterLink
      ><template v-if="at < cookbooks.length - 2">, </template
      ><template v-else-if="at === cookbooks.length - 2">{{ ' and ' }}</template>
    </template>
  </p>
</template>
