import { Link } from 'react-router'
import type { DemoClass } from '../app/demoClass'

export const demoClass: DemoClass = 'real'

export function NotFoundPage() {
  return (
    <>
      <h1>404: page not found</h1>
      <p>
        <Link to="/">Back to the home page</Link>
      </p>
    </>
  )
}
