import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { PriceProvenance } from './PriceProvenance'

// 2026-12-01 09:05 in the local zone, so the expected HH:MM does not depend on the machine.
const asOf = new Date(2026, 11, 1, 9, 5).toISOString()

describe('PriceProvenance', () => {
  it('words a stale price as confirmed at checkout', () => {
    render(<PriceProvenance source="stale" asOf={asOf} />)
    expect(screen.getByText(/Price as of 09:05, confirmed at checkout\./)).toBeInTheDocument()
    expect(screen.getByText('ERP: simulated')).toBeInTheDocument()
  })

  it('words a cached price', () => {
    render(<PriceProvenance source="cache" asOf={asOf} />)
    expect(screen.getByText(/Price as of 09:05 \(cached\)/)).toBeInTheDocument()
  })

  it('words a live price', () => {
    render(<PriceProvenance source="live" asOf={asOf} />)
    expect(screen.getByText(/Live price as of 09:05/)).toBeInTheDocument()
  })

  it('keeps the preview wording for a simulated price, without the ERP tag', () => {
    render(<PriceProvenance source="simulated" asOf={asOf} />)
    expect(screen.getByText(/As of .*\(simulated\)/)).toBeInTheDocument()
    expect(screen.queryByText('ERP: simulated')).not.toBeInTheDocument()
  })
})
