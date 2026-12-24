<script setup lang="ts">
import { useId } from 'vue'
import type { PantryLocationDetail } from '@/api'
import AppToggleChip from '@/ui/AppToggleChip.vue'

const place = defineModel<string>()

defineProps<{ locations: PantryLocationDetail[] }>()

const labelId = useId()
</script>

<template>
  <div role="group" :aria-labelledby="labelId" class="flex flex-wrap items-center gap-2 pointer-coarse:gap-3">
    <span :id="labelId" class="text-sm text-ink-muted">Add to</span>
    <AppToggleChip
      v-for="location in locations"
      :key="location.id"
      :label="location.name"
      :pressed="location.id === place"
      :data-pantry-add-place="location.id"
      @mousedown.prevent
      @toggle="place = location.id"
    />
  </div>
</template>
