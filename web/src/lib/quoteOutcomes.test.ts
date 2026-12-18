import { describe, expect, it } from 'vitest'
import { MATURITY_DAYS, SAMPLE_AS_OF, sampleQuotes } from '../data/quoteOutcomes'
import { chainQuotes, cohortQuotes, weekOf, type Quote } from './quoteOutcomes'

const quote = (extra: Partial<Quote> & Pick<Quote, 'id' | 'createdOn' | 'outcome'>): Quote => ({
  model: 'entry-door',
  total: 634,
  ...extra,
})

describe('cohortQuotes over the sample', () => {
  const cohort = cohortQuotes(sampleQuotes, SAMPLE_AS_OF, MATURITY_DAYS)

  it('counts ten mature chains, six converted, two declined, two unexplained, one young, one revision', () => {
    expect(cohort).toMatchObject({
      counted: 10,
      converted: 6,
      declined: 2,
      unexplained: 2,
      young: 1,
      revisions: 1,
      conversionRate: 0.6,
    })
  })

  it('names the unexplained quotes to chase, oldest first', () => {
    expect(cohort.toChase.map((chain) => chain.id)).toEqual(['Q-006', 'Q-009'])
  })

  it('groups the counted chains by the Monday of the week they were configured', () => {
    expect(cohort.weeks).toEqual([
      { weekOf: '2026-11-09', counted: 4, converted: 3 },
      { weekOf: '2026-11-16', counted: 3, converted: 2 },
      { weekOf: '2026-11-23', counted: 2, converted: 0 },
      { weekOf: '2026-11-30', counted: 1, converted: 1 },
    ])
  })
})

describe('chainQuotes', () => {
  it('folds a revision into its original, created when the original was, with the latest outcome', () => {
    const chains = chainQuotes([
      quote({ id: 'A', createdOn: '2026-11-01', outcome: 'open', total: 100 }),
      quote({ id: 'A2', createdOn: '2026-11-05', outcome: 'open', total: 120, revisionOf: 'A' }),
      quote({
        id: 'A3',
        createdOn: '2026-11-09',
        outcome: 'ordered',
        total: 110,
        revisionOf: 'A2',
      }),
      quote({ id: 'B', createdOn: '2026-11-02', outcome: 'declined', reason: 'Price' }),
    ])
    expect(chains).toEqual([
      {
        id: 'A',
        createdOn: '2026-11-01',
        model: 'entry-door',
        total: 110,
        outcome: 'ordered',
        reason: undefined,
        revisions: 2,
      },
      {
        id: 'B',
        createdOn: '2026-11-02',
        model: 'entry-door',
        total: 634,
        outcome: 'declined',
        reason: 'Price',
        revisions: 0,
      },
    ])
  })

  it('ends a cycle of revisions and leaves each quote its own chain', () => {
    const chains = chainQuotes([
      quote({ id: 'A', createdOn: '2026-11-01', outcome: 'open', revisionOf: 'B' }),
      quote({ id: 'B', createdOn: '2026-11-02', outcome: 'ordered', revisionOf: 'A' }),
    ])
    expect(chains.map((chain) => [chain.id, chain.revisions])).toEqual([
      ['A', 0],
      ['B', 0],
    ])
  })

  it('keeps a revision whose original is missing as its own chain', () => {
    expect(
      chainQuotes([quote({ id: 'X2', createdOn: '2026-11-05', outcome: 'open', revisionOf: 'X' })]),
    ).toHaveLength(1)
  })
})

describe('maturity and the unexplained bucket', () => {
  it('leaves a young quote out whatever happened to it', () => {
    const cohort = cohortQuotes(
      [
        quote({ id: 'old', createdOn: '2026-12-01', outcome: 'open' }),
        quote({ id: 'new-win', createdOn: '2026-12-10', outcome: 'ordered' }),
      ],
      '2026-12-18',
    )
    expect(cohort).toMatchObject({ counted: 1, converted: 0, young: 1, conversionRate: 0 })
  })

  it('treats a decline without a reason as unexplained and has no rate with nothing counted', () => {
    expect(
      cohortQuotes(
        [quote({ id: 'd', createdOn: '2026-11-01', outcome: 'declined' })],
        '2026-12-18',
      ),
    ).toMatchObject({ counted: 1, declined: 0, unexplained: 1 })
    expect(cohortQuotes([], '2026-12-18').conversionRate).toBeUndefined()
    expect(
      cohortQuotes([quote({ id: 'y', createdOn: '2026-12-17', outcome: 'ordered' })], '2026-12-18')
        .conversionRate,
    ).toBeUndefined()
  })

  it('counts a chain as mature on the day the window closes', () => {
    const quotes = [quote({ id: 'edge', createdOn: '2026-12-04', outcome: 'ordered' })]
    expect(cohortQuotes(quotes, '2026-12-18', 14).counted).toBe(1)
    expect(cohortQuotes(quotes, '2026-12-17', 14).counted).toBe(0)
  })
})

describe('weekOf', () => {
  it('returns the Monday of the week', () => {
    expect(weekOf('2026-12-18')).toBe('2026-12-14')
    expect(weekOf('2026-12-14')).toBe('2026-12-14')
    expect(weekOf('2026-12-20')).toBe('2026-12-14')
    expect(weekOf('2027-01-03')).toBe('2026-12-28')
  })
})
