<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { formatCommentDay, formerMember } from '@/features/recipeComments/recipeComments'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { loadActivity, markActivitySeen, type CookbookActivityEntry } from './cookbookActivitySource'
import { formatNewCount, newWord, nothingYet, describeActivityKind } from './cookbookActivityText'
import { useCookbookActivity } from './useCookbookActivity'

const props = defineProps<{
  cookbookId: string
  /** Where a recipe of this cookbook is read. */
  recipeTo: (recipeId: string) => string
}>()

const activity = useCookbookActivity()
const open = ref(false)
const status = ref<'loading' | 'ready' | 'failed'>('loading')
const entries = ref<CookbookActivityEntry[]>([])
const problem = ref<string | null>(null)
let reading = 0

// The panel stands beside the page, from which another cookbook can be opened.
watch(() => props.cookbookId, () => (open.value = false))

async function load() {
  const mine = ++reading
  status.value = 'loading'
  problem.value = null
  try {
    const read = await loadActivity(props.cookbookId)
    if (mine !== reading) return
    entries.value = read
    status.value = 'ready'
  } catch (error) {
    if (mine !== reading) return
    problem.value = getFailureMessage(toFailure(error))
    status.value = 'failed'
    return
  }
  const newest = entries.value[0]?.at
  if (!newest) return
  try {
    await markActivitySeen(props.cookbookId, newest)
    activity.markSeen(props.cookbookId)
  } catch {
    // Silent: it is still new next time.
  }
}

function show() {
  entries.value = []
  open.value = true
  void load()
}
</script>

<template>
  <div>
    <AppButton variant="secondary" data-activity-open @click="show">
      Activity
      <span v-if="activity.getCount(cookbookId) > 0" class="font-normal text-ink-muted" data-activity-new-count>{{ formatNewCount(activity.getCount(cookbookId)) }}</span>
    </AppButton>
    <AppSidePanel v-model:open="open" title="Activity" beside>
      <div data-activity-sheet>
        <p v-if="status === 'loading'" class="text-ink-muted">Loading…</p>
        <div v-else-if="status === 'failed'" class="space-y-3">
          <AppAlert title="Could not load the activity" data-activity-failed>{{ problem }}</AppAlert>
          <AppButton variant="secondary" label="Try again" @click="load" />
        </div>
        <p v-else-if="entries.length === 0" class="text-ink-muted" data-activity-empty>{{ nothingYet }}</p>
        <ul v-else class="space-y-4">
          <li v-for="(entry, at) in entries" :key="at" data-activity-entry :data-kind="entry.kind">
            <p class="break-words">
              <b>{{ entry.personName ?? formerMember }}</b>
              {{ ' ' + describeActivityKind(entry.kind) + ' ' }}
              <RouterLink :to="recipeTo(entry.recipeId)" class="inline-flex min-h-(--kf-hit) items-center underline" @click="open = false">{{ entry.recipeTitle }}</RouterLink>
              {{ ' ' }}
              <span v-if="entry.isNew" class="rounded-full bg-accent-soft px-2 py-0.5 text-xs font-semibold text-accent-soft-ink" data-activity-is-new>{{ newWord }}</span>
            </p>
            <p class="text-sm text-ink-muted break-words">{{ [entry.householdName, formatCommentDay(entry.at)].filter(Boolean).join(' · ') }}</p>
            <p v-if="entry.comment" class="line-clamp-2 break-words whitespace-pre-line" data-activity-comment>{{ entry.comment }}</p>
          </li>
        </ul>
      </div>
    </AppSidePanel>
  </div>
</template>
