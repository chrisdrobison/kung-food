<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import { buildFoodConflictNotices } from './foodConflictNotices'

const props = defineProps<{ conflicts: readonly RecipeFoodConflictDetail[] | undefined }>()

const notices = computed(() => buildFoodConflictNotices(props.conflicts ?? []))
</script>

<template>
  <div v-if="notices.length > 0" class="mb-4 space-y-2 sm:max-w-xl" data-recipe-conflicts>
    <AppAlert
      v-for="notice in notices"
      :key="notice.key"
      :tone="notice.kind === 'Allergy' ? 'bad' : 'caution'"
      data-recipe-conflict
      :data-kind="notice.kind"
      :data-food="notice.food"
      >{{ notice.text }}</AppAlert
    >
  </div>
</template>
