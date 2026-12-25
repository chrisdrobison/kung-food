<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { formerMember } from '@/features/recipeComments/recipeComments'
import { formatDayWords } from '@/features/text/formatDayWords'
import AppAlert from '@/ui/AppAlert.vue'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { loadActivity, markActivitySeen, type CookbookActivityEntry } from './cookbookActivitySource'
import { newWord, nothingYet, describeActivityKind, whatsNew } from './cookbookActivityText'
import { useCookbookActivity } from './useCookbookActivity'

/** The panel of what's new in one cookbook, which reads it and marks it seen. The page draws it once, apart from the button. */
const props = defineProps<{
  cookbookId: string
  /** Where a recipe of this cookbook is read. */
  recipeTo: (recipeId: string) => string
  /** Set for a cookbook another household shares, whose recipe page opens its comments from an entry about one. */
  shared?: boolean
  /** Finds the button on the page now, which takes the focus when the panel closes. */
  findButton: () => HTMLElement | null | undefined
}>()

const activity = useCookbookActivity()
const open = defineModel<boolean>('open', { default: false })
const status = ref<'loading' | 'ready' | 'failed'>('loading')
const entries = ref<CookbookActivityEntry[]>([])
const problem = ref<string | null>(null)
let reading = 0

const findEntryAddress = (entry: CookbookActivityEntry) =>
  `${props.recipeTo(entry.recipeId)}${props.shared && entry.kind === 'Commented' ? '?comments' : ''}`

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

function reload() {
  entries.value = []
  void load()
}

// Closing drops a read still under way, so nothing is marked seen that was not shown.
watch(open, (now) => (now ? reload() : reading++), { immediate: true })
</script>

<template>
  <AppSidePanel v-model:open="open" :title="whatsNew" beside :focus-after-close="findButton">
    <div data-activity-sheet>
      <p v-if="status === 'loading'" class="text-ink-muted">Loading…</p>
      <div v-else-if="status === 'failed'" class="space-y-3">
        <AppAlert title="Could not load what's new" data-activity-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>
      <p v-else-if="entries.length === 0" class="text-ink-muted" data-activity-empty>{{ nothingYet }}</p>
      <ul v-else class="divide-y divide-line border-t border-line">
        <li v-for="(entry, at) in entries" :key="at" class="flex gap-3 py-3.5" data-activity-entry :data-kind="entry.kind">
          <AppAvatar :name="entry.personName" />
          <div class="min-w-0 flex-1 [overflow-wrap:anywhere]">
            <p>
              <b>{{ entry.personName ?? formerMember }}</b>
              {{ ' ' + describeActivityKind(entry.kind) + ' ' }}
              <RouterLink :to="findEntryAddress(entry)" class="inline-flex min-h-(--kf-hit) items-center font-semibold" @click="open = false">{{ entry.recipeTitle }}</RouterLink>
            </p>
            <p v-if="entry.comment" class="mt-1 line-clamp-2 whitespace-pre-line" data-activity-comment>{{ entry.comment }}</p>
            <p class="mt-0.5 text-sm text-ink-muted">
              {{ [entry.householdName, formatDayWords(entry.at)].filter(Boolean).join(' · ') }}<template v-if="entry.isNew"> · <span class="font-bold text-cook-text" data-activity-is-new>{{ newWord }}</span></template>
            </p>
          </div>
        </li>
      </ul>
    </div>
  </AppSidePanel>
</template>
