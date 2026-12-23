<script setup lang="ts">
import { computed, useId } from 'vue'
import { RouterLink } from 'vue-router'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import RenameTag from './RenameTag.vue'
import type { ListOrder, RecipeFilters, TimeLimit } from './recipeFilters'
import { TAG_FILTER_MAX, buildTagKey, type TagCount } from './tags'
import { chooseTone, type Person } from './verdicts'

const props = defineProps<{
  filters: RecipeFilters
  order: ListOrder | null
  searching: boolean
  /** How many recipes are shown, or null while that is not known. */
  shown: number | null
  description?: string
  people: readonly Person[]
  cookbooks: ReadonlyArray<{ id: string; name: string }>
  cookbooksOffline: boolean
  cookbookCounts: ReadonlyMap<string, number>
  tags: readonly TagCount[]
  tagCounts: ReadonlyMap<string, number>
  /** Why the pantry cannot answer, or null when it can. */
  pantryProblem: string | null
  pantryEmpty: boolean
  renameNotice: string
}>()

const emit = defineEmits<{
  change: [change: Partial<RecipeFilters>]
  order: [order: ListOrder | null]
  toggleLiked: [id: string]
  toggleTag: [label: string]
  clearAll: []
  renamed: [from: string, to: TagCount]
}>()

const open = defineModel<boolean>('open', { default: false })
const desktop = useMediaQuery('(min-width: 64rem)')
const reasonId = useId()

const times: { label: string; value: TimeLimit | null }[] = [
  { label: 'Any time', value: null },
  { label: '1 hr', value: 60 },
  { label: '30 min', value: 30 },
]
const orders = computed<{ label: string; value: ListOrder | null }[]>(() => [
  { label: props.searching ? 'Best match' : 'By name', value: null },
  { label: 'Fewest to buy', value: 'pantry' },
  { label: 'Use soon', value: 'expiring' },
])
const chosenKeys = computed(() => new Set(props.filters.tags.map(buildTagKey)))
const showWords = computed(() => `Show ${props.shown} ${props.shown === 1 ? 'recipe' : 'recipes'}`)
</script>

<template>
  <AppSidePanel v-model:open="open" title="Filters" :description="description" beside data-filter-sheet>
    <div class="space-y-5 pb-2">
      <section v-if="people.length > 0" class="space-y-2" aria-labelledby="filter-liked" data-liked-filter>
        <p id="filter-liked" class="text-sm font-semibold">Liked by</p>
        <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip
            v-for="person in people"
            :key="person.id"
            :label="person.name"
            :pressed="filters.liked.includes(person.id)"
            data-liked-toggle
            @toggle="emit('toggleLiked', person.id)"
          >
            <template #leading><AppAvatar small :name="person.name" :tone="chooseTone(people, person.id)" /></template>
          </AppToggleChip>
        </div>
      </section>
      <section class="space-y-2" aria-labelledby="filter-time" data-time-filter>
        <p id="filter-time" class="text-sm font-semibold">Time to cook</p>
        <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip v-for="time in times" :key="time.label" :label="time.label" :pressed="filters.time === time.value" @toggle="emit('change', { time: time.value })" />
        </div>
      </section>
      <div>
        <div data-everything-filter>
          <AppCheckbox
            :model-value="filters.makeNow && !pantryProblem"
            label="We have everything"
            :disabled="!!pantryProblem"
            :describedby="pantryProblem ? reasonId : undefined"
            @update:model-value="(on) => emit('change', { makeNow: on })"
          />
        </div>
        <p v-if="pantryProblem" class="text-sm text-ink-muted" data-pantry-reason>
          <span :id="reasonId">{{ pantryProblem }}</span>
          <RouterLink v-if="pantryEmpty" to="/pantry" class="ms-2 inline-flex min-h-(--kf-hit) items-center underline">Open the pantry</RouterLink>
        </p>
        <div data-never-filter>
          <AppCheckbox :model-value="filters.neverCooked" label="Never cooked" @update:model-value="(on) => emit('change', { neverCooked: on })" />
        </div>
      </div>
      <section v-if="!pantryProblem" class="space-y-2" aria-labelledby="filter-order" data-order-filter>
        <p id="filter-order" class="text-sm font-semibold">Order</p>
        <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip v-for="choice in orders" :key="choice.label" :label="choice.label" :pressed="order === choice.value" @toggle="emit('order', choice.value)" />
        </div>
      </section>
      <section v-if="cookbooksOffline || cookbooks.length > 0" class="space-y-2" aria-labelledby="filter-cookbooks" data-cookbook-filter>
        <p id="filter-cookbooks" class="text-sm font-semibold">Cookbook</p>
        <p v-if="cookbooksOffline" class="text-sm text-ink-muted" data-cookbook-offline>Cookbooks need a connection.</p>
        <div v-else class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip
            v-for="cookbook in cookbooks"
            :key="cookbook.id"
            :label="cookbook.name"
            :count="cookbookCounts.get(cookbook.id) ?? 0"
            :pressed="filters.cookbook === cookbook.id"
            :disabled="filters.cookbook !== cookbook.id && !cookbookCounts.get(cookbook.id)"
            data-cookbook-toggle
            @toggle="emit('change', { cookbook: filters.cookbook === cookbook.id ? null : cookbook.id })"
          />
        </div>
      </section>
      <section v-if="tags.length > 0" class="space-y-2" aria-labelledby="filter-tags" data-tag-filter>
        <p id="filter-tags" class="text-sm font-semibold">Tags</p>
        <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip
            v-for="tag in tags"
            :key="tag.label"
            :label="tag.label"
            :count="tagCounts.get(buildTagKey(tag.label)) ?? 0"
            :pressed="chosenKeys.has(buildTagKey(tag.label))"
            :disabled="!chosenKeys.has(buildTagKey(tag.label)) && (!tagCounts.get(buildTagKey(tag.label)) || chosenKeys.size >= TAG_FILTER_MAX)"
            data-tag-toggle
            @toggle="emit('toggleTag', tag.label)"
          />
        </div>
        <RenameTag :tags="tags" @renamed="(from, now) => emit('renamed', from, now)" />
        <p role="status" class="text-sm text-ink-muted" data-tag-rename-notice>{{ renameNotice }}</p>
      </section>
    </div>
    <template #foot>
      <AppButton v-if="!desktop && shown !== null" class="flex-1" :label="showWords" data-filter-show @click="open = false" />
      <AppButton :class="desktop ? 'flex-1' : ''" :variant="desktop ? 'secondary' : 'quiet'" label="Clear all" data-filter-clear @click="emit('clearAll')" />
    </template>
  </AppSidePanel>
</template>
