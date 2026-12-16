<script setup lang="ts">
import { RouterLink } from 'vue-router'

defineProps<{ tags: string[] }>()
</script>

<template>
  <nav v-if="tags.length > 0" aria-label="Tags" data-recipe-tags>
    <ul class="flex flex-wrap gap-2">
      <li v-for="tag in tags" :key="tag">
        <RouterLink
          :to="{ path: '/recipes', query: { tag } }"
          data-recipe-tag
          class="inline-flex min-h-(--kf-target) items-center rounded-full bg-sunken px-3 text-ink ring-1 ring-line"
          >{{ tag }}</RouterLink
        >
      </li>
    </ul>
  </nav>
</template>
