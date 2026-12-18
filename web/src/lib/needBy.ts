import { formatDate } from './format'

const DAY_MS = 86_400_000
const ISO_DATE = /^(\d{4})-(\d{2})-(\d{2})$/

/** A calendar date as `YYYY-MM-DD` in the local time zone. */
export function toIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}

/** Today as a calendar date; the clock is a parameter so tests can pin it. */
export function todayIso(now: Date = new Date()): string {
  return toIsoDate(now)
}

function utcOf(isoDate: string): number | undefined {
  const match = ISO_DATE.exec(isoDate)
  if (!match) return undefined
  const [, year, month, day] = match.map(Number)
  const utc = Date.UTC(year, month - 1, day)
  const date = new Date(utc)
  const roundTrips =
    date.getUTCFullYear() === year && date.getUTCMonth() === month - 1 && date.getUTCDate() === day
  return roundTrips ? utc : undefined
}

/** Whether the text is a real calendar date written `YYYY-MM-DD`. */
export function isIsoDate(text: string): boolean {
  return utcOf(text) !== undefined
}

/** The calendar date `days` after (or, negative, before) `isoDate`. Counted in UTC so daylight saving never adds or loses a day. */
export function addDays(isoDate: string, days: number): string {
  const utc = utcOf(isoDate)
  if (utc === undefined) throw new RangeError(`not a calendar date: ${isoDate}`)
  const date = new Date(utc + days * DAY_MS)
  return `${date.getUTCFullYear()}-${String(date.getUTCMonth() + 1).padStart(2, '0')}-${String(date.getUTCDate()).padStart(2, '0')}`
}

/** Whole days from `from` to `to`; negative when `to` is earlier. */
export function daysBetween(from: string, to: string): number {
  const a = utcOf(from)
  const b = utcOf(to)
  if (a === undefined || b === undefined)
    throw new RangeError(`not a calendar date: ${from} / ${to}`)
  return Math.round((b - a) / DAY_MS)
}

/** What a lead time means against a need-by date. */
export interface NeedByOutcome {
  /** The calendar date the line is ready to ship: today plus the lead time. */
  readyOn: string
  /** Days between being ready and the need-by date; negative when the date is missed. */
  slackDays: number
  /** Whether the need-by date is met. */
  met: boolean
}

/** Adds the lead time to today and compares with the need-by date, in calendar days. */
export function assessNeedBy(today: string, leadTimeDays: number, needBy: string): NeedByOutcome {
  const readyOn = addDays(today, leadTimeDays)
  const slackDays = daysBetween(readyOn, needBy)
  return { readyOn, slackDays, met: slackDays >= 0 }
}

function days(count: number): string {
  return count === 1 ? '1 day' : `${count} days`
}

/** The lead time in words: `10-day lead time`, or `ships from stock` for none. */
export function leadTimeLabel(leadTimeDays: number): string {
  return leadTimeDays === 0 ? 'ships from stock' : `${leadTimeDays}-day lead time`
}

/** One sentence for the buyer: when the line is ready and how that sits against the need-by date. */
export function needByMessage(outcome: NeedByOutcome, leadTimeDays: number): string {
  const ready = `Ready to ship ${formatDate(outcome.readyOn)} (${leadTimeLabel(leadTimeDays)})`
  if (outcome.slackDays === 0) return `${ready}, on your need-by date.`
  if (outcome.met) return `${ready}, ${days(outcome.slackDays)} to spare.`
  return `${ready}, ${days(-outcome.slackDays)} after your need-by date.`
}

/** The parts of a cart line the order lead time reads. */
export interface LeadTimeLine {
  productName: string
  configuration?: { leadTimeDays: number }
}

/** The order's lead time: the slowest configured line sets it; a line without a configuration ships from stock. */
export interface OrderLeadTime {
  leadTimeDays: number
  /** The product that sets the lead time, or undefined when every line ships from stock. */
  setBy?: string
}

/** The slowest line of the order and its lead time. */
export function orderLeadTime(lines: readonly LeadTimeLine[]): OrderLeadTime {
  let slowest: OrderLeadTime = { leadTimeDays: 0 }
  for (const line of lines) {
    const leadTimeDays = line.configuration?.leadTimeDays ?? 0
    if (leadTimeDays > slowest.leadTimeDays) {
      slowest = { leadTimeDays, setBy: line.productName }
    }
  }
  return slowest
}
