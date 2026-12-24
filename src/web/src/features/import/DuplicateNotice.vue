<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { DuplicateLine } from './duplicateNotice'

defineProps<{ lines: DuplicateLine[] }>()
</script>

<template>
  <div data-duplicate-notice>
    <p v-for="line in lines" :key="line.lead" class="flex flex-wrap items-center gap-x-1.5">
      <span>{{ line.lead }}</span>{{ ' ' }}
      <span v-for="(item, index) in line.items" :key="item.recipeId">
        <RouterLink :to="item.to" class="inline-flex min-h-(--kf-hit) items-center font-semibold [overflow-wrap:anywhere] text-primary underline">{{ item.title }}</RouterLink>{{ index < line.items.length - 1 ? ', ' : '' }}
      </span>
    </p>
  </div>
</template>
