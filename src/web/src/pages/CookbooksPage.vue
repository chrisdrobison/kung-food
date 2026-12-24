<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import CookbookFormPanel from '@/features/cookbook/CookbookFormPanel.vue'
import CookbookShelfBook from '@/features/cookbook/CookbookShelfBook.vue'
import { getFailureMessage, formatRecipeCount, formatSharedWith } from '@/features/cookbook/cookbookSource'
import { useCookbookList } from '@/features/cookbook/useCookbooks'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { useSharedCookbookList } from '@/features/cookbookSharing/useSharedCookbooks'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'

const { status, data: cookbooks, failure, retry } = useCookbookList()
const { data: shared } = useSharedCookbookList()
const activity = useCookbookActivity()
const household = useHouseholdStore()
const router = useRouter()
const wide = useMediaQuery('(min-width: 64rem)')
const creating = ref(false)

onMounted(() => void household.resolve())

const openCreatedCookbook = (cookbook: { id: string }) => router.push(`/cookbooks/${cookbook.id}`)

const shelf = 'mt-5 grid grid-cols-2 gap-x-4.5 gap-y-7 sm:grid-cols-[repeat(auto-fill,minmax(11.875rem,1fr))] sm:gap-x-7 sm:gap-y-8.5'
</script>

<template>
  <div class="px-4 pt-6 pb-6 md:px-6 lg:px-10 lg:pt-9 lg:pb-12">
    <div class="flex items-center gap-2">
      <RouterLink v-if="!wide" to="/recipes" aria-label="Back to recipes" class="-ml-2.5 inline-flex size-11 shrink-0 items-center justify-center rounded-[10px] text-ink" data-back-to-recipes>
        <AppIcon name="lucide:chevron-left" class="size-6" aria-hidden="true" />
      </RouterLink>
      <h1 class="mr-auto min-w-0 text-[2.25rem] lg:text-[2.875rem]">Cookbooks</h1>
      <AppButton v-if="wide" label="New cookbook" icon="lucide:plus" data-new-cookbook @click="creating = true" />
      <AppIconButton v-else full variant="primary" icon="lucide:plus" label="New cookbook" data-new-cookbook @click="creating = true" />
    </div>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading cookbooks…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your cookbooks" data-cookbooks-failed>{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <p v-else-if="!cookbooks?.length" class="mt-4 text-ink-muted" data-cookbooks-empty>No cookbooks yet.</p>

    <ul v-else :class="shelf" data-cookbook-list>
      <li v-for="cookbook in cookbooks" :key="cookbook.id" class="min-w-0">
        <CookbookShelfBook
          :to="`/cookbooks/${cookbook.id}`"
          :name="cookbook.name"
          :colour="cookbook.colour"
          :cover="cookbook.cover"
          :count="formatRecipeCount(cookbook.recipeCount)"
          :new-count="activity.getCount(cookbook.id)"
          :who="formatSharedWith(cookbook.sharedWith)"
          :household-id="household.householdId"
          data-cookbook-row
        />
      </li>
    </ul>

    <section v-if="shared?.length" class="mt-10" aria-labelledby="shared-with-you">
      <h2 id="shared-with-you" class="text-[1.625rem] font-bold">Shared with you</h2>
      <ul :class="shelf" data-shared-cookbook-list>
        <li v-for="cookbook in shared" :key="cookbook.id" class="min-w-0">
          <CookbookShelfBook
            :to="`/cookbooks/shared/${cookbook.id}`"
            :name="cookbook.name"
            :colour="cookbook.colour"
            :cover="cookbook.cover"
            :count="formatRecipeCount(cookbook.recipeCount)"
            :new-count="activity.getCount(cookbook.id)"
            :who="`From ${cookbook.householdName}`"
            :household-id="household.householdId"
            :cookbook-id="cookbook.id"
            data-shared-cookbook
          />
        </li>
      </ul>
    </section>

    <CookbookFormPanel v-model:open="creating" @saved="openCreatedCookbook" />
  </div>
</template>
