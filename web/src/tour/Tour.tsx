import { lazy, Suspense } from 'react'
import { useSearchParams } from 'react-router'
import { findStep, TOUR_PARAM } from './steps'

// The rail and its styles load only when a stop is open, so a visitor who never takes the tour
// downloads nothing for it.
const TourRail = lazy(() => import('./TourRail'))

/** Mounts the guided tour when the URL names one of its stops. Preview builds only. */
export function Tour() {
  const [params] = useSearchParams()
  const id = params.get(TOUR_PARAM)
  const step = id === null ? undefined : findStep(id)
  if (!step) return null
  return (
    <Suspense fallback={null}>
      <TourRail step={step} />
    </Suspense>
  )
}
