<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import CookbookFormDialog from '@/features/cookbook/CookbookFormDialog.vue'
import CookbookTile from '@/features/cookbook/CookbookTile.vue'
import { getFailureMessage, formatRecipeCount } from '@/features/cookbook/cookbookSource'
import { useCookbookList } from '@/features/cookbook/useCookbooks'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { useSharedCookbookList } from '@/features/cookbookSharing/useSharedCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data: cookbooks, failure, retry } = useCookbookList()
const { data: shared } = useSharedCookbookList()
const activity = useCookbookActivity()
const router = useRouter()
const creating = ref(false)

const openCreatedCookbook = (cookbook: { id: string }) => router.push(`/cookbooks/${cookbook.id}`)
</script>

<template>
  <div class="p-4 md:p-6">
    <div class="flex items-center justify-between gap-3">
      <div class="flex min-w-0 items-baseline gap-2">
        <h1 class="text-title font-semibold">Cookbooks</h1>
        <span v-if="cookbooks" class="text-lg text-ink-muted" data-cookbooks-count>{{ cookbooks.length }}</span>
      </div>
      <AppButton label="New cookbook" data-new-cookbook @click="creating = true" />
    </div>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading cookbooks…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your cookbooks" data-cookbooks-failed>{{ failure ? getFailureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <ul v-else-if="cookbooks?.length" class="mt-4 grid grid-cols-[repeat(auto-fill,minmax(16rem,1fr))] gap-3" data-cookbook-list>
      <li v-for="cookbook in cookbooks" :key="cookbook.id">
        <CookbookTile :to="`/cookbooks/${cookbook.id}`" :name="cookbook.name" :count="formatRecipeCount(cookbook.recipeCount)" :new-count="activity.getCount(cookbook.id)" data-cookbook-row />
      </li>
    </ul>

    <section v-if="shared?.length" class="mt-8" aria-labelledby="shared-with-you">
      <h2 id="shared-with-you" class="text-xl font-semibold">Shared with you</h2>
      <ul class="mt-3 grid grid-cols-[repeat(auto-fill,minmax(16rem,1fr))] gap-3" data-shared-cookbook-list>
        <li v-for="cookbook in shared" :key="cookbook.id">
          <CookbookTile
            :to="`/cookbooks/shared/${cookbook.id}`"
            :name="cookbook.name"
            :count="formatRecipeCount(cookbook.recipeCount)"
            :from="cookbook.householdName"
            :new-count="activity.getCount(cookbook.id)"
            data-shared-cookbook
          />
        </li>
      </ul>
    </section>

    <CookbookFormDialog v-model:open="creating" @saved="openCreatedCookbook" />
  </div>
</template>
