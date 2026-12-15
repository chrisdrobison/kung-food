<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { usePantry } from '@/features/pantry/usePantry'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSheet from '@/ui/AppSheet.vue'

export interface PantryFood {
  id: string
  name: string
}

const props = defineProps<{ foods: PantryFood[]; notFoods: number }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ done: [count: number] }>()

const { pantry, status, problem, load, stockFoods } = usePantry()

// The location chosen last in the sheet outlives it, so a later food starts there.
const lastChosen = ref<string | null>(null)
const ticked = ref<Record<string, boolean>>({})
const where = ref<Record<string, string>>({})
const working = ref(false)

const locations = computed(() => pantry.value?.locations ?? [])
const options = computed(() => locations.value.map((location) => ({ label: location.name, value: location.id })))
const none = computed(() => props.foods.every((food) => !ticked.value[food.id]))

function startingPlace(foodId: string) {
  const stocked = locations.value.find((location) => location.stock.some((stock) => stock.foodId === foodId))
  if (stocked) return stocked.id
  const last = locations.value.find((location) => location.id === lastChosen.value)
  return (last ?? locations.value[0])?.id ?? ''
}

function arrange() {
  ticked.value = Object.fromEntries(props.foods.map((food) => [food.id, true]))
  where.value = Object.fromEntries(props.foods.map((food) => [food.id, startingPlace(food.id)]))
}

function choose(foodId: string, locationId: string) {
  where.value[foodId] = locationId
  lastChosen.value = locationId
}

watch(
  open,
  async (now) => {
    if (!now) return
    problem.value = null
    await load()
    if (open.value) arrange()
  },
  { immediate: true },
)

async function confirm() {
  if (working.value) return
  const entries = props.foods.filter((food) => ticked.value[food.id]).map((food) => ({ foodId: food.id, locationId: where.value[food.id] ?? '' }))
  working.value = true
  try {
    if (await stockFoods(entries)) {
      open.value = false
      emit('done', entries.length)
    }
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSheet v-model:open="open" title="Put in pantry">
    <p v-if="status === 'loading' || status === 'idle'" class="text-ink-muted">Loading the pantry…</p>
    <AppAlert v-else-if="status === 'failed'" data-pantry-put-problem>{{ problem }}</AppAlert>
    <p v-else-if="locations.length === 0" class="space-y-2" data-pantry-put-no-location>
      The pantry has no location yet.
      <RouterLink to="/pantry" class="inline-flex min-h-11 items-center underline" @click="open = false">Add one in the pantry</RouterLink>
    </p>
    <form v-else class="space-y-3" novalidate @submit.prevent="confirm">
      <p class="text-ink-muted">Checked foods go in as have.</p>
      <ul class="divide-y divide-line">
        <li v-for="food in foods" :key="food.id" class="space-y-2 py-2" data-pantry-put :data-food-id="food.id">
          <AppCheckbox v-model="ticked[food.id]" :label="food.name" />
          <AppSelect
            :model-value="where[food.id]"
            :label="`Location for ${food.name}`"
            :options="options"
            :disabled="!ticked[food.id]"
            @update:model-value="choose(food.id, $event)"
          />
        </li>
      </ul>
      <p v-if="notFoods > 0" class="text-ink-muted" data-pantry-put-not-foods>
        {{ notFoods === 1 ? '1 checked item is not a food and is not offered.' : `${notFoods} checked items are not foods and are not offered.` }}
      </p>
      <AppAlert v-if="problem" data-pantry-put-problem>{{ problem }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" data-pantry-put-cancel @click="open = false" />
        <AppButton type="submit" label="Put in pantry" :loading="working" :disabled="none" data-pantry-put-confirm />
      </div>
    </form>
  </AppSheet>
</template>
