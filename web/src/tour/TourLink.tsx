import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { searchFor, tourSteps } from './steps'

/**
 * A link that opens the first stop of the guided tour. The first one in the document (the header's)
 * takes focus back when the tour closes.
 */
export function TourLink({
  className,
  children = 'Take the tour',
}: {
  className?: string
  children?: ReactNode
}) {
  const first = tourSteps[0]
  return (
    <Link
      className={className}
      to={{ pathname: first.href, search: searchFor(first) }}
      data-tour-launcher=""
    >
      {children}
    </Link>
  )
}
