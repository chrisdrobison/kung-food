import {
  getCalendarFeedStatus,
  replaceCalendarFeed,
  turnOffCalendarFeed,
  turnOnCalendarFeed,
  type CalendarFeedAddress,
  type CalendarFeedStatus,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadFeedStatus(): Promise<CalendarFeedStatus> {
  const householdId = await useHouseholdStore().resolve()
  return (await getCalendarFeedStatus({ path: { householdId } })).data
}

export async function turnFeedOn(): Promise<CalendarFeedAddress> {
  const householdId = await useHouseholdStore().resolve()
  return (await turnOnCalendarFeed({ path: { householdId } })).data
}

export async function replaceFeedAddress(): Promise<CalendarFeedAddress> {
  const householdId = await useHouseholdStore().resolve()
  return (await replaceCalendarFeed({ path: { householdId } })).data
}

export async function turnFeedOff(): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await turnOffCalendarFeed({ path: { householdId } })
}
