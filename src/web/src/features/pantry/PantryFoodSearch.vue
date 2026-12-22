<script setup lang="ts">
import { computed, ref } from 'vue'
import type { FoundFoodDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { useFoodSearch } from './useFoodSearch'

const props = withDefaults(
  defineProps<{
    label: string
    /** What choosing a food does, on its button. */
    action: string
    actionFor: (name: string) => string
    held: string[]
    start?: string
  }>(),
  { start: '' },
)
const emit = defineEmits<{ choose: [food: FoundFoodDetail] }>()

const text = ref(props.start)
const { found, searching, problem } = useFoodSearch(text)

const choices = computed(() => (found.value ?? []).filter((food) => !props.held.includes(food.id)))

function choose(food: FoundFoodDetail) {
  emit('choose', food)
  text.value = ''
}
</script>

<template>
  <div class="space-y-2" data-pantry-add-food-form>
    <AppSearchField v-model="text" :label="label" :maxlength="100" clear-label="Clear the food search" @clear="text = ''" />
    <p v-if="searching && choices.length === 0" class="text-ink-muted">Looking for foods…</p>
    <p v-else-if="!searching && found && choices.length === 0" class="text-ink-muted" data-pantry-food-nothing>
      {{ found.length === 0 ? 'No food by that name.' : 'Already here.' }}
    </p>
    <ul v-if="choices.length > 0" class="divide-y divide-line" data-pantry-food-results>
      <li v-for="food in choices" :key="food.id" class="flex items-center justify-between gap-2 py-1" data-pantry-food-result :data-food-id="food.id">
        <span class="min-w-0 break-words">{{ food.name }}</span>
        <AppButton variant="secondary" :label="action" :aria-label="actionFor(food.name)" data-pantry-add-food @click="choose(food)" />
      </li>
    </ul>
    <AppAlert v-if="problem" tone="caution">{{ problem }}</AppAlert>
  </div>
</template>
