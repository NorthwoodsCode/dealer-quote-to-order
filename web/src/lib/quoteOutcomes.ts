import { addDays, daysBetween } from './needBy'

/** What became of a quote: an order, a decline, or nothing yet. */
export type QuoteOutcome = 'ordered' | 'declined' | 'open'

/** One configured quote as a ledger would record it. */
export interface Quote {
  id: string
  /** The calendar date the quote was first configured. */
  createdOn: string
  model: string
  total: number
  outcome: QuoteOutcome
  /** When the order was placed or the quote declined. */
  outcomeOn?: string
  /** Why the buyer declined, when they said. */
  reason?: string
  /** The quote this one revises; a revision counts with its original. */
  revisionOf?: string
}

/** An original quote and its revisions, counted once with the latest outcome. */
export interface QuoteChain {
  id: string
  createdOn: string
  model: string
  total: number
  outcome: QuoteOutcome
  reason?: string
  /** How many revisions followed the original. */
  revisions: number
}

/** One cohort week: the quotes first configured in that week and how many became orders. */
export interface WeekRow {
  /** The Monday the week starts on. */
  weekOf: string
  counted: number
  converted: number
}

/** The cohort over every quote old enough to judge. */
export interface QuoteCohort {
  asOf: string
  maturityDays: number
  /** Chains old enough to count. */
  counted: number
  converted: number
  /** Declined with a reason. */
  declined: number
  /** Open, or declined without a reason: the ones to chase. */
  unexplained: number
  /** Chains younger than the maturity window, left out whatever happened to them. */
  young: number
  /** Revisions folded into their originals. */
  revisions: number
  /** Converted over counted, or undefined when nothing is old enough to count. */
  conversionRate?: number
  weeks: WeekRow[]
  toChase: QuoteChain[]
}

function rootOf(quote: Quote, byId: Map<string, Quote>, seen = new Set<string>()): Quote {
  if (!quote.revisionOf || seen.has(quote.id)) return quote
  const parent = byId.get(quote.revisionOf)
  if (!parent) return quote
  seen.add(quote.id)
  return rootOf(parent, byId, seen)
}

/** Folds revisions into their originals: one chain per root, created when the root was, with the latest quote's outcome, reason and total. */
export function chainQuotes(quotes: readonly Quote[]): QuoteChain[] {
  const byId = new Map(quotes.map((quote) => [quote.id, quote]))
  const chains = new Map<string, { root: Quote; latest: Quote; revisions: number }>()
  for (const quote of quotes) {
    const root = rootOf(quote, byId)
    const chain = chains.get(root.id) ?? { root, latest: root, revisions: 0 }
    if (quote.id !== root.id) {
      chain.revisions += 1
      if (quote.createdOn >= chain.latest.createdOn) chain.latest = quote
    }
    chains.set(root.id, chain)
  }
  return [...chains.values()]
    .map(({ root, latest, revisions }) => ({
      id: root.id,
      createdOn: root.createdOn,
      model: latest.model,
      total: latest.total,
      outcome: latest.outcome,
      reason: latest.reason,
      revisions,
    }))
    .sort((a, b) => a.createdOn.localeCompare(b.createdOn) || a.id.localeCompare(b.id))
}

/** The Monday of the week a date falls in. */
export function weekOf(isoDate: string): string {
  const dayOfWeek = new Date(`${isoDate}T00:00:00Z`).getUTCDay()
  const sinceMonday = (dayOfWeek + 6) % 7
  return addDays(isoDate, -sinceMonday)
}

function isUnexplained(chain: QuoteChain): boolean {
  return chain.outcome === 'open' || (chain.outcome === 'declined' && !chain.reason)
}

/**
 * Counts what became of the quotes old enough to judge: a chain is mature once `maturityDays` have
 * passed since its original was configured; younger chains are left out whatever happened to them,
 * so quick wins do not flatter the rate.
 */
export function cohortQuotes(
  quotes: readonly Quote[],
  asOf: string,
  maturityDays: number = 14,
): QuoteCohort {
  const chains = chainQuotes(quotes)
  const mature = chains.filter((chain) => daysBetween(chain.createdOn, asOf) >= maturityDays)
  const converted = mature.filter((chain) => chain.outcome === 'ordered')
  const declined = mature.filter((chain) => chain.outcome === 'declined' && chain.reason)
  const toChase = mature.filter(isUnexplained)
  const weeks = new Map<string, WeekRow>()
  for (const chain of mature) {
    const key = weekOf(chain.createdOn)
    const row = weeks.get(key) ?? { weekOf: key, counted: 0, converted: 0 }
    row.counted += 1
    if (chain.outcome === 'ordered') row.converted += 1
    weeks.set(key, row)
  }
  return {
    asOf,
    maturityDays,
    counted: mature.length,
    converted: converted.length,
    declined: declined.length,
    unexplained: toChase.length,
    young: chains.length - mature.length,
    revisions: chains.reduce((sum, chain) => sum + chain.revisions, 0),
    conversionRate: mature.length > 0 ? converted.length / mature.length : undefined,
    weeks: [...weeks.values()].sort((a, b) => a.weekOf.localeCompare(b.weekOf)),
    toChase,
  }
}
