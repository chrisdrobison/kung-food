<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { Fraction, MenuDishDetail } from '@/api'
import { scaleText } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { photoFacts } from '@/features/recipe/photo/recipePhoto'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import MenuScaleDialog from './MenuScaleDialog.vue'

const props = defineProps<{
  dish: MenuDishDetail
  online: boolean
  problem?: string | null
  /** Whether the scale was kept. */
  setScale: (scale: Fraction) => Promise<boolean>
  remove: () => Promise<boolean>
}>()

const household = useHouseholdStore()
const scaling = ref(false)

const scale = computed(() => scaleText(props.dish.scale))
const facts = computed(() =>
  props.dish.photo && props.dish.photo.state !== 'Failed' && !props.dish.recipeGone
    ? photoFacts(household.householdId ? { householdId: household.householdId, recipeId: props.dish.recipeId } : null, props.dish.photo)
    : null,
)
</script>

<template>
  <li class="grid grid-cols-[3.5rem_minmax(0,1fr)] gap-x-3 gap-y-1" data-menu-dish :data-dish-id="dish.id">
    <span class="block size-14 overflow-hidden rounded-lg">
      <AppPhoto
        v-if="facts"
        fill
        lazy
        data-menu-dish-photo
        alt=""
        sizes="4rem"
        :width="facts.width"
        :height="facts.height"
        :placeholder="facts.placeholder"
        :avif="facts.sources?.avif"
        :webp="facts.sources?.webp"
        :src="facts.sources?.src"
      />
      <span v-else class="flex size-full items-center justify-center bg-sunken text-ink-muted" aria-hidden="true"><AppIcon name="lucide:image" class="size-6" /></span>
    </span>
    <div class="min-w-0 space-y-1">
      <div class="flex items-start gap-1">
        <RouterLink
          v-if="!dish.recipeGone"
          :to="{ path: `/recipes/${dish.recipeId}`, query: scale === '1' ? {} : { scale } }"
          class="flex min-h-(--kf-target) min-w-0 flex-1 items-center font-semibold no-underline"
          data-menu-dish-title
          ><span class="min-w-0 [overflow-wrap:anywhere]">{{ dish.title }}</span></RouterLink
        >
        <span v-else class="flex min-h-(--kf-target) min-w-0 flex-1 items-center font-semibold text-ink-muted [overflow-wrap:anywhere]" data-menu-dish-title>{{ dish.title }}</span>
        <AppMenu
          :label="`More for ${dish.title}`"
          :items="[{ label: 'Remove', icon: 'lucide:trash-2', danger: true, disabled: !online, data: { 'data-menu-dish-remove': '' }, onSelect: () => void remove() }]"
        />
      </div>
      <p v-if="dish.recipeGone" class="text-sm text-ink-muted" data-menu-dish-gone>Recipe gone</p>
      <AppButton
        v-else
        small
        variant="quiet"
        :label="`${scale}×`"
        :aria-label="`Scale of ${dish.title}: ${scale}. Change it`"
        :disabled="!online"
        data-menu-dish-scale
        @click="scaling = true"
      />
    </div>
    <MenuScaleDialog v-if="scaling" v-model:open="scaling" :dish="dish" :save="setScale" :problem="problem" />
  </li>
</template>
