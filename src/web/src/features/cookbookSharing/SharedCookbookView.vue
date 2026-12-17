<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { failureMessage } from '@/features/cookbook/cookbookSource'
import { todayLocal } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { type SharedCookbookContents, leaveShared } from './cookbookSharingSource'

const props = defineProps<{ cookbook: SharedCookbookContents }>()

const router = useRouter()
const household = useHouseholdStore()
const today = todayLocal()

const removing = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)

const menu = computed<MenuItem[]>(() => [
  {
    label: 'Remove',
    icon: 'lucide:trash-2',
    danger: true,
    data: { 'data-shared-cookbook-remove': '' },
    onSelect: () => {
      problem.value = null
      removing.value = true
    },
  },
])

async function remove() {
  working.value = true
  problem.value = null
  try {
    await leaveShared(props.cookbook.id)
    removing.value = false
    await router.replace('/cookbooks')
  } catch (error) {
    problem.value = failureMessage(failureOf(error))
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div class="p-4 md:p-6" data-shared-cookbook-page>
    <RouterLink to="/cookbooks" class="inline-flex min-h-(--kf-target) items-center gap-1 text-sm text-ink-muted underline">
      <AppIcon name="lucide:chevron-left" class="size-4" aria-hidden="true" />Cookbooks
    </RouterLink>
    <div class="flex items-center justify-between gap-3">
      <h1 tabindex="-1" class="min-w-0 text-2xl font-semibold break-words outline-none" data-cookbook-name>
        {{ cookbook.name }} <span class="ml-1 text-lg font-normal text-ink-muted" data-cookbook-count>{{ cookbook.recipes.length }}</span>
      </h1>
      <AppMenu label="More for this cookbook" :items="menu" />
    </div>
    <p class="text-ink-muted break-words" data-shared-from>From {{ cookbook.householdName }}</p>
    <p v-if="cookbook.description" class="mt-1 break-words whitespace-pre-line text-ink-muted" data-cookbook-description>{{ cookbook.description }}</p>

    <ul class="mt-4 grid grid-cols-1 gap-x-4 gap-y-3 sm:grid-cols-[repeat(auto-fill,minmax(13rem,1fr))] sm:gap-y-6" data-recipe-list>
      <li v-for="recipe in cookbook.recipes" :key="recipe.id" data-shared-recipe>
        <RecipeCard
          :recipe="recipe"
          :household-id="household.householdId"
          :today="today"
          :cookbook-id="cookbook.id"
          :to="`/cookbooks/shared/${cookbook.id}/recipes/${recipe.id}`"
        />
      </li>
    </ul>

    <AppDialog v-model:open="removing" title="Remove this cookbook?">
      <div class="space-y-3">
        <p data-shared-remove-warning>You will need a new link to read it again.</p>
        <AppAlert v-if="problem">{{ problem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removing = false" />
        <AppButton variant="danger" label="Remove" :loading="working" data-shared-cookbook-remove-confirm @click="remove" />
      </template>
    </AppDialog>
  </div>
</template>
