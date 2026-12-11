<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail } from '@/api'
import { conflictsLimit } from '@/features/household/foodLimits'
import AppAlert from '@/ui/AppAlert.vue'
import { foodConflictNotices } from './foodConflictNotices'

const props = defineProps<{ conflicts: readonly RecipeFoodConflictDetail[] | undefined; householdAvoidsFoods: boolean | undefined }>()

const notices = computed(() => foodConflictNotices(props.conflicts ?? []))
</script>

<template>
  <div v-if="notices.length > 0 || householdAvoidsFoods" class="mb-4 space-y-2 sm:max-w-xl" data-recipe-conflicts-area>
    <div v-if="notices.length > 0" class="space-y-2" data-recipe-conflicts>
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
    <p v-if="householdAvoidsFoods" class="text-sm text-ink-muted" data-conflicts-limit>{{ conflictsLimit }}</p>
  </div>
</template>
