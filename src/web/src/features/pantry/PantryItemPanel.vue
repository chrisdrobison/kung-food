<script setup lang="ts">
import { computed } from 'vue'
import type { PantryAmount, PantryLocationDetail, PantryStockDetail, StockState } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppChoiceButtons from '@/ui/AppChoiceButtons.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import PantryAmountForm from './PantryAmountForm.vue'
import PantryFoodLink from './PantryFoodLink.vue'
import { isSameStock } from './pantryFoods'
import type { Tile } from './pantryTiles'
import PantryUseByField from './PantryUseByField.vue'
import PantryUseInRecipes from './PantryUseInRecipes.vue'

const props = defineProps<{
  stock: PantryStockDetail
  /** The state shown, which may not be saved yet. */
  state: StockState
  locations: PantryLocationDetail[]
  /** The item's use-by words, when it is due soon. */
  due: Tile | undefined
  onList: boolean
  offline: boolean
  /** A change of the pantry is on its way. */
  busy: boolean
  saveUseBy: (stockId: string, useBy: string | null) => Promise<boolean>
  link: (stockId: string, foodId: string) => Promise<boolean>
  focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ state: [state: StockState]; amount: [amount: PantryAmount | null]; move: [locationId: string]; addToShopping: []; remove: [] }>()

const locked = computed(() => props.busy || props.offline)
const stateOptions = [
  { label: 'Have', value: 'Have', icon: 'lucide:check' as const },
  { label: 'Low', value: 'Low', icon: 'lucide:info' as const },
  { label: 'Out', value: 'Out', icon: 'lucide:triangle-alert' as const },
]
const keptIn = computed(() => props.locations.find((location) => location.stock.some((held) => held.id === props.stock.id))?.id)
const places = computed(() =>
  props.locations.map((location) => ({
    label: location.name,
    value: location.id,
    disabled: location.id !== keptIn.value && location.stock.some((held) => isSameStock(held, props.stock)),
  })),
)

/** Binds the id when the field is drawn: the field saves as it leaves, when the panel already has the next item. */
const makeUseBySaver = (stockId: string) => (useBy: string | null) => props.saveUseBy(stockId, useBy)
</script>

<template>
  <AppSidePanel v-model:open="open" :title="stock.name" :description="due?.words" :description-tone="due?.tone" beside :focus-after-close="focusAfterClose">
    <div :key="stock.id" class="space-y-5" data-pantry-item-panel :data-stock-id="stock.id">
      <div>
        <h3 class="mb-1.5 font-sans text-sm font-semibold">How much is left</h3>
        <AppChoiceButtons
          label="How much is left"
          :options="stateOptions"
          :model-value="state"
          :disabled="offline"
          data-pantry-panel-state
          @update:model-value="emit('state', $event as StockState)"
        />
        <PantryAmountForm class="mt-2" :stock="stock" :locked="locked" :offline="offline" @save="emit('amount', $event)" />
      </div>

      <PantryUseByField v-if="state !== 'Out'" :use-by="stock.useBy ?? null" :offline="offline" :save="makeUseBySaver(stock.id)" />

      <PantryFoodLink v-if="!stock.foodId" :name="stock.name" :locked="locked" :link="(foodId) => link(stock.id, foodId)" />

      <PantryUseInRecipes v-if="!offline" :stock-id="stock.id" :food-id="stock.foodId ?? null" />

      <div v-if="locations.length > 1">
        <h3 class="mb-1.5 font-sans text-sm font-semibold">Kept in</h3>
        <AppChoiceButtons label="Kept in" :options="places" :model-value="keptIn" :disabled="offline" data-pantry-panel-places @update:model-value="emit('move', $event!)" />
      </div>
    </div>

    <template #foot>
      <AppButton
        class="flex-1"
        variant="secondary"
        :label="onList ? 'On your shopping list' : 'Add to shopping'"
        :disabled="onList || offline"
        data-pantry-add-shopping
        @click="emit('addToShopping')"
      />
      <AppButton variant="quiet" class="text-tone-bad-ink" label="Remove" :disabled="locked" data-pantry-remove @click="emit('remove')" />
    </template>
  </AppSidePanel>
</template>
