import type { EdiComparison, EdiLineStatus, EdiReconciliationRow } from '../api/storefrontApi'
import { formatMoney, formatSignedMoney } from './format'

const ACK_CODES: Record<EdiLineStatus, string> = {
  accepted: 'IA',
  'price-changed': 'IP',
  'quantity-changed': 'IQ',
  rejected: 'IR',
}

/** The ACK01 code the 855 carries for a mapped line status. */
export function ackCode(status: EdiLineStatus): string {
  return ACK_CODES[status]
}

/** A variance percentage with its sign and two decimals: `+6.39%`. */
export function formatPercent(value: number): string {
  const text = `${value.toFixed(2)}%`
  return value > 0 ? `+${text}` : text
}

/** The partner's totals in one sentence: the net over the invoiced lines, then what is not counted. */
export function reconciliationSummary(partner: {
  partnerId: string
  currency: string
  compared: number
  differing: number
  pending: number
  ambiguous: number
  unmatched: number
  net: number
  absolute: number
}): string {
  const lines = partner.compared === 1 ? 'line' : 'lines'
  const parts = [`${partner.pending} pending`]
  if (partner.ambiguous > 0) parts.push(`${partner.ambiguous} ambiguous`)
  if (partner.unmatched > 0) parts.push(`${partner.unmatched} unmatched`)
  return (
    `${partner.partnerId}: ${formatSignedMoney(partner.net, partner.currency)} net on ` +
    `${partner.compared} invoiced ${lines} (${partner.differing} differing, absolute ` +
    `${formatMoney(partner.absolute, partner.currency)}), ${parts.join(', ')}`
  )
}

/** The first line whose invoice carries another price than the acknowledgment, as one sentence; undefined when none does. */
export function firstDifference(rows: EdiReconciliationRow[]): string | undefined {
  const row = rows.find((candidate) => candidate.comparison === 'differs')
  if (!row || row.acknowledgedUnitPrice === undefined || row.invoicedUnitPrice === undefined) {
    return undefined
  }
  return (
    `First difference: line ${row.lineNumber}, acknowledged ` +
    `${formatMoney(row.acknowledgedUnitPrice, row.currency)}, invoiced ` +
    `${formatMoney(row.invoicedUnitPrice, row.currency)} (${formatSignedMoney(row.delta ?? 0, row.currency)} over the line).`
  )
}

/**
 * One sentence on a set of rows no differing line already describes: what is still waiting, or that
 * nothing was compared, before a clean verdict is given. A line with no invoice, an ambiguous match
 * or no match is named, never counted as clean.
 */
export function reconciliationVerdict(
  rows: readonly Pick<EdiReconciliationRow, 'comparison'>[],
): string {
  const count = (comparison: EdiComparison) =>
    rows.filter((row) => row.comparison === comparison).length
  const differing = count('differs')
  const compared = differing + count('matched')
  const waiting = (['pending', 'ambiguous', 'unmatched'] as const)
    .map((comparison) => [count(comparison), comparison] as const)
    .filter(([n]) => n > 0)
    .map(([n, comparison]) => `${n} ${comparison}`)
  if (waiting.length > 0) {
    const soFar = compared > 0 ? `; ${compared} compared so far, ${differing} differing` : ''
    return `Not compared yet: ${waiting.join(', ')}${soFar}.`
  }
  if (compared === 0) return 'No line to compare.'
  if (differing > 0)
    return `${differing} of ${compared} invoiced lines differ from the acknowledgment.`
  return 'Every invoiced line carries its acknowledged price.'
}
