import type { MenuDetail } from '@/api'
import { formatShortDay } from '@/features/planning/weekDates'
import { countStampMinutes, formatClockTime, formatHourLabel, formatStampTime, readDay, writeStamp } from './menuTimes'

/** The least room between the middles of two hour labels, and between the last one and the serving line, in pixels. */
const labelSpacing = 56
const servingClearance = 84

export interface MenuBar {
  dishId: string
  /** Where the bar starts on the scale, 0 to 1. Every bar ends at serving. */
  from: number
  /** How much of the bar, from serving back, is cooking: 0 to 1. */
  cooking: number
  words: string
}

export interface AxisTick {
  /** Where on the scale, 0 to 1. */
  at: number
  label: string
}

export interface MenuAxis {
  start: string
  end: string
  ticks: AxisTick[]
  serveLabel: string
}

/** The first and last minute of the scale: the last whole hour before the first start, and serving. Null when nothing has a time. */
function findSpan(menu: MenuDetail) {
  const serving = menu.timeline.find((entry) => entry.kind === 'Serve')
  const first = menu.timeline.find((entry) => entry.kind !== 'Serve')
  if (!serving || !first) return null
  return { from: (Math.ceil(countStampMinutes(first.at) / 60) - 1) * 60, to: countStampMinutes(serving.at), serving: serving.at }
}

/** A bar for each dish with a time, from the server's timeline. */
export function buildMenuBars(menu: MenuDetail): MenuBar[] {
  const span = findSpan(menu)
  if (!span) return []
  const servingDay = readDay(span.serving)
  const times = new Map<string, { start?: string; cook?: string }>()
  for (const entry of menu.timeline) {
    if (entry.kind === 'Serve' || !entry.dishId) continue
    times.set(entry.dishId, { ...times.get(entry.dishId), [entry.kind === 'Start' ? 'start' : 'cook']: entry.at })
  }
  return [...times].map(([dishId, { start, cook }]) => {
    const began = countStampMinutes((start ?? cook)!)
    const length = span.to - began
    const write = (stamp: string) => formatStampTime(stamp, servingDay)
    return {
      dishId,
      from: (began - span.from) / (span.to - span.from),
      cooking: cook && length > 0 ? (span.to - countStampMinutes(cook)) / length : 0,
      words: !start ? `Start cooking ${write(cook!)}` : cook ? `Start ${write(start)}, cook ${write(cook)}` : `Start ${write(start)}`,
    }
  })
}

/** 1, 2, 3, 6 or 12 hours, then whole days: the first step whose labels have room. */
function chooseStepMinutes(minutesApart: number) {
  const hours = minutesApart / 60
  return (([1, 2, 3, 6, 12].find((step) => step >= hours) ?? Math.ceil(hours / 24) * 24) * 60)
}

function writeTickLabel(minutes: number) {
  const hour = (((minutes % 1440) + 1440) % 1440) / 60
  return hour === 0 ? formatShortDay(readDay(writeStamp(minutes))) : formatHourLabel(hour)
}

/** The scale above the bars for a track this wide, with no label touching another or the serving one. */
export function buildMenuAxis(menu: MenuDetail, width: number): MenuAxis | null {
  const span = findSpan(menu)
  if (!span) return null
  const length = span.to - span.from
  const step = chooseStepMinutes((labelSpacing * length) / width)
  const ticks: AxisTick[] = []
  for (let minutes = Math.ceil(span.from / step) * step; minutes < span.to; minutes += step) {
    const at = (minutes - span.from) / length
    if (width * (1 - at) >= servingClearance) ticks.push({ at, label: writeTickLabel(minutes) })
  }
  return { start: writeStamp(span.from), end: span.serving, ticks, serveLabel: `Serve ${formatClockTime(span.serving)}` }
}

/** Where a time falls on the scale, 0 to 1; null when it is off it. */
export function findPlaceOnAxis(axis: MenuAxis, stamp: string): number | null {
  const from = countStampMinutes(axis.start)
  const at = (countStampMinutes(stamp) - from) / (countStampMinutes(axis.end) - from)
  return at >= 0 && at <= 1 ? at : null
}
