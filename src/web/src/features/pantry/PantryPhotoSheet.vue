<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { KnownFoodDetail, PantryLocationDetail, PantryPlacement } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppFilesInput from '@/ui/AppFilesInput.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSheet from '@/ui/AppSheet.vue'
import PantryFoodChoices, { type PantryFood } from './PantryFoodChoices.vue'
import PantryFoodSearch from './PantryFoodSearch.vue'
import { failureMessage, photosRefusal, proposeFromPhotos, proposeFromReceipt } from './pantrySource'
import { usePantry } from './usePantry'

const props = withDefaults(defineProps<{ locations: PantryLocationDetail[]; mode?: 'shelf' | 'receipt' }>(), { mode: 'shelf' })
const open = defineModel<boolean>('open', { default: false })

const { problem, stockFoods } = usePantry()

const files = ref<File[]>([])
const location = ref('')
const stage = ref<'choose' | 'reading' | 'proposed'>('choose')
const refusal = ref<string | null>(null)
const foods = ref<PantryFood[]>([])
const notMatched = ref<string[]>([])
const choosingFor = ref<string | null>(null)
const entries = ref<PantryPlacement[]>([])
const working = ref(false)

const options = computed(() => props.locations.map((place) => ({ label: place.name, value: place.id })))
const nothing = computed(() => foods.value.length === 0 && notMatched.value.length === 0)

watch(
  open,
  (now) => {
    if (!now) return
    files.value = []
    stage.value = 'choose'
    refusal.value = null
    entries.value = []
    problem.value = null
    if (!props.locations.some((place) => place.id === location.value)) location.value = props.locations[0]?.id ?? ''
  },
  { immediate: true },
)

async function read() {
  const why = photosRefusal(files.value)
  if (why) {
    refusal.value = why
    return
  }
  refusal.value = null
  stage.value = 'reading'
  try {
    const proposal = await (props.mode === 'receipt' ? proposeFromReceipt : proposeFromPhotos)(files.value)
    foods.value = proposal.foods.map((food) => ({ id: food.foodId, name: food.name }))
    notMatched.value = proposal.notMatched
    choosingFor.value = null
    stage.value = 'proposed'
  } catch (error) {
    refusal.value = failureMessage(error)
    stage.value = 'choose'
  }
}

function change(foodId: string, to: KnownFoodDetail) {
  foods.value = foods.value.map((food) => (food.id === foodId ? { id: to.id, name: to.name } : food))
}

function useFor(name: string, food: KnownFoodDetail) {
  foods.value = [...foods.value, { id: food.id, name: food.name }]
  notMatched.value = notMatched.value.filter((other) => other !== name)
  choosingFor.value = null
}

async function confirm() {
  if (working.value) return
  working.value = true
  try {
    if (await stockFoods(entries.value)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSheet v-model:open="open" :title="mode === 'receipt' ? 'From a receipt' : 'Add from a photo'">
    <form v-if="stage === 'choose'" class="space-y-3" novalidate data-pantry-photo-choose @submit.prevent="read">
      <AppFilesInput v-model="files" label="Photos" accept="image/*" :hint="mode === 'receipt' ? 'A long receipt can go in up to three photos. They are not kept.' : 'One to three photos. They are not kept.'" name="pantry-photos" />
      <AppSelect v-model="location" label="Location for the photos" :options="options" />
      <AppAlert v-if="refusal" data-pantry-photo-refusal>{{ refusal }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Read photos" data-pantry-photo-read />
      </div>
    </form>

    <p v-else-if="stage === 'reading'" class="text-ink-muted" role="status" data-pantry-photo-reading>{{ mode === 'receipt' ? 'Reading the receipt…' : 'Reading the photos…' }}</p>

    <form v-else class="space-y-3" novalidate data-pantry-photo-proposed @submit.prevent="confirm">
      <p v-if="nothing" class="text-ink-muted" data-pantry-photo-nothing>No foods found in the photos.</p>
      <template v-if="foods.length > 0">
        <PantryFoodChoices v-model:entries="entries" :foods="foods" :locations="locations" :fallback="location" changeable @change="change" />
      </template>
      <div v-if="notMatched.length > 0" data-pantry-photo-not-matched>
        <p class="text-ink-muted">Not added. Choose a food to add one.</p>
        <ul class="divide-y divide-line">
          <li v-for="name in notMatched" :key="name" class="space-y-2 py-2">
            <div class="flex items-center justify-between gap-2">
              <span class="min-w-0 break-words">{{ name }}</span>
              <AppButton
                variant="quiet"
                :label="choosingFor === name ? 'Skip' : 'Choose a food'"
                :aria-label="choosingFor === name ? `Skip ${name}` : `Choose a food for ${name}`"
                data-pantry-choose-food
                @click="choosingFor = choosingFor === name ? null : name"
              />
            </div>
            <PantryFoodSearch
              v-if="choosingFor === name"
              :label="`Food for ${name}`"
              action="Use"
              :action-for="(food) => `Use ${food} for ${name}`"
              :held="foods.map((food) => food.id)"
              :start="name"
              @choose="useFor(name, $event)"
            />
          </li>
        </ul>
      </div>
      <AppAlert v-if="problem" data-pantry-photo-problem>{{ problem }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Put in pantry" :loading="working" :disabled="entries.length === 0" data-pantry-photo-confirm />
      </div>
    </form>
  </AppSheet>
</template>
