import type { Quote } from '../lib/quoteOutcomes'

/** The day the sample cohort is read. */
export const SAMPLE_AS_OF = '2026-12-18'

/** Days a quote must have aged before it is counted. */
export const MATURITY_DAYS = 14

/**
 * Twelve synthetic quotes for the concept page: ten originals old enough to count, one younger
 * than the window, one revision of an open original. Not from any real buyer or job.
 */
export const sampleQuotes: Quote[] = [
  {
    id: 'Q-001',
    createdOn: '2026-11-09',
    model: 'entry-door',
    total: 634,
    outcome: 'ordered',
    outcomeOn: '2026-11-12',
  },
  {
    id: 'Q-002',
    createdOn: '2026-11-10',
    model: 'entry-door',
    total: 939,
    outcome: 'ordered',
    outcomeOn: '2026-11-11',
  },
  { id: 'Q-003', createdOn: '2026-11-12', model: 'entry-door', total: 729, outcome: 'open' },
  {
    id: 'Q-004',
    createdOn: '2026-11-13',
    model: 'entry-door',
    total: 939,
    outcome: 'declined',
    outcomeOn: '2026-11-20',
    reason: 'Lead time missed the need-by date',
  },
  {
    id: 'Q-005',
    createdOn: '2026-11-16',
    model: 'entry-door',
    total: 659,
    outcome: 'ordered',
    outcomeOn: '2026-11-18',
  },
  { id: 'Q-006', createdOn: '2026-11-17', model: 'entry-door', total: 789, outcome: 'open' },
  {
    id: 'Q-007',
    createdOn: '2026-11-19',
    model: 'entry-door',
    total: 634,
    outcome: 'ordered',
    outcomeOn: '2026-11-24',
  },
  {
    id: 'Q-008',
    createdOn: '2026-11-23',
    model: 'entry-door',
    total: 1_034,
    outcome: 'declined',
    outcomeOn: '2026-11-25',
    reason: 'Price',
  },
  { id: 'Q-009', createdOn: '2026-11-24', model: 'entry-door', total: 694, outcome: 'open' },
  {
    id: 'Q-010',
    createdOn: '2026-12-01',
    model: 'entry-door',
    total: 634,
    outcome: 'ordered',
    outcomeOn: '2026-12-03',
  },
  {
    id: 'Q-011',
    createdOn: '2026-12-10',
    model: 'entry-door',
    total: 729,
    outcome: 'ordered',
    outcomeOn: '2026-12-11',
  },
  {
    id: 'Q-012',
    createdOn: '2026-11-19',
    model: 'entry-door',
    total: 789,
    outcome: 'ordered',
    outcomeOn: '2026-11-20',
    revisionOf: 'Q-003',
  },
]
