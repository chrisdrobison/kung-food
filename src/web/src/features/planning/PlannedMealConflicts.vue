<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail } from '@/api'
import { buildFoodConflictNotices } from '@/features/recipe/foodConflictNotices'
import AppIcon from '@/ui/AppIcon.vue'

const props = defineProps<{ name: string; conflicts: readonly RecipeFoodConflictDetail[] | undefined }>()

const notices = computed(() => buildFoodConflictNotices(props.conflicts ?? []))
</script>

<template>
  <ul v-if="notices.length > 0" class="space-y-1" :aria-label="`Foods someone does not eat in ${name}`" data-planned-conflicts>
    <li
      v-for="notice in notices"
      :key="notice.key"
      class="flex gap-2 rounded-md border p-2 text-sm"
      :class="
        notice.kind === 'Allergy'
          ? 'border-2 border-tone-bad-line bg-tone-bad font-semibold text-tone-bad-ink'
          : 'border-tone-caution-line bg-tone-caution text-tone-caution-ink'
      "
      data-planned-conflict
      :data-kind="notice.kind"
      :data-food="notice.food"
    >
      <AppIcon :name="notice.kind === 'Allergy' ? 'lucide:triangle-alert' : 'lucide:info'" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      <span class="min-w-0 break-words">{{ notice.text }}</span>
    </li>
  </ul>
</template>
