<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { ShoppingItemDetail } from '@/api'
import { weightNote } from '@/features/recipe/recipeModel'
import type { UnitSystem } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { formatItemAmount, formatShownAmount } from './shoppingAmount'
import { amountHelp, parseShoppingAmount, type TypedAmount } from './shoppingAmountText'

const props = defineProps<{
  item: ShoppingItemDetail
  system: UnitSystem
  /** The recipes the item is for, each with its day when a plan says. */
  recipes: { id: string; title: string; day: string | null }[]
  offline: boolean
  busy: boolean
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ amount: [amount: TypedAmount | null]; takeOff: [recipeId: string]; have: []; remove: [] }>()

const shown = computed(() => formatItemAmount(props.item, props.system).text.replaceAll('~', ''))
const needed = computed(() => (props.item.needed ? formatShownAmount(props.item.needed, props.system).text : ''))
const estimate = computed(() => !!(props.item.amount.estimate || props.item.needed?.estimate))

const text = ref('')
/** The text as last shown or saved; only other text is saved. */
let baseline = ''
const problem = ref<string | undefined>(undefined)

function restore() {
  text.value = baseline = shown.value
  problem.value = undefined
}

watch([() => props.item.id, open], restore, { immediate: true })
watch(shown, () => text.value === baseline && restore())

/** Saves what was typed, and says whether the field could be read. */
function saveAmount() {
  problem.value = undefined
  if (text.value === baseline) return true
  if (!text.value.trim()) {
    if (!props.item.needed) {
      restore()
      return true
    }
    baseline = text.value
    emit('amount', null)
    return true
  }
  const amount = parseShoppingAmount(text.value)
  if (!amount) {
    problem.value = amountHelp
    return false
  }
  baseline = text.value
  emit('amount', amount)
  return true
}

function finish() {
  if (saveAmount()) open.value = false
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="item.text" beside :focus-after-close="focusAfterClose">
    <div class="space-y-5" data-shopping-item-panel>
      <div class="space-y-2">
        <form novalidate data-shopping-amount-form @submit.prevent="saveAmount" @focusout="saveAmount" @keydown.esc.capture="restore">
          <AppField v-model="text" label="How much" name="shopping-item-amount" placeholder="Any amount" autocomplete="off" :error="problem" />
        </form>
        <div v-if="needed || estimate" class="flex items-center gap-1">
          <p v-if="needed" class="text-ink-muted" data-shopping-needed>Needed: {{ needed }}</p>
          <AppInfo v-if="estimate" label="About estimated weights"><p data-weight-note>{{ weightNote }}</p></AppInfo>
        </div>
      </div>

      <section v-if="recipes.length > 0">
        <h3 class="mb-1.5 font-sans text-sm font-semibold">For</h3>
        <ul class="space-y-2">
          <li v-for="recipe in recipes" :key="recipe.id" class="flex items-center gap-3" data-shopping-for>
            <div class="min-w-0 flex-1">
              <p class="text-[1.0625rem] break-words">{{ recipe.title }}</p>
              <p v-if="recipe.day" class="text-[0.9375rem] text-ink-muted">{{ recipe.day }}</p>
            </div>
            <AppButton
              variant="quiet"
              label="Take off"
              :aria-label="`Take off ${recipe.title}`"
              :disabled="busy || offline"
              data-shopping-remove-recipe
              :data-recipe-id="recipe.id"
              @click="emit('takeOff', recipe.id)"
            />
          </li>
        </ul>
      </section>

      <div class="flex flex-col items-start gap-1 border-t border-line pt-2.5">
        <AppButton variant="quiet" class="-ml-2 text-primary" icon="lucide:refrigerator" label="We have it already" :disabled="busy || offline" data-shopping-have @click="emit('have')" />
        <AppButton variant="quiet" class="-ml-2 text-tone-bad-ink" icon="lucide:trash-2" label="Take it off the list" :disabled="busy" data-shopping-delete @click="emit('remove')" />
      </div>
    </div>

    <template #foot>
      <AppButton class="flex-1" label="Done" data-shopping-done @click="finish" />
    </template>
  </AppSidePanel>
</template>
