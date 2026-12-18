import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderApp, signedOut, stubFetch } from '../test/renderApp'

describe('QuoteOutcomesPage', () => {
  it('carries the concept ribbon and the cohort over the sample quotes', async () => {
    stubFetch(signedOut)
    renderApp('/insights/quote-outcomes')
    expect(await screen.findByRole('heading', { name: 'Quote outcomes' })).toBeInTheDocument()
    expect(screen.getByText('Concept: not implemented')).toBeInTheDocument()
    expect(screen.getByTestId('outcomes-headline')).toHaveTextContent(
      '6 of 10 quotes became orders (60%).',
    )
    const counts = screen.getByLabelText('Cohort counts')
    expect(within(counts).getByText('Unexplained').nextElementSibling).toHaveTextContent('2')
    expect(within(counts).getByText('Too young to count').nextElementSibling).toHaveTextContent('1')
    const chase = within(screen.getByRole('region', { name: 'To chase' }))
    expect(chase.getAllByRole('row')).toHaveLength(3)
    expect(chase.getByRole('row', { name: /Q-006/ })).toHaveTextContent('Nov 17, 2026')
    const weeks = within(screen.getByRole('region', { name: 'By week configured' }))
    expect(weeks.getByRole('row', { name: /Nov 23, 2026/ })).toHaveTextContent('0%')
  })
})
