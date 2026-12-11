import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { useGetCurrentSessionQuery } from '../api/storefrontApi'

interface RequireOpsProps {
  /** What needs the ops user, as the start of a sentence: "The ops console". */
  subject: string
  children: ReactNode
}

/** Shows its children to the ops user and a sign-in hint to everybody else. */
export function RequireOps({ subject, children }: RequireOpsProps) {
  const { data: session, isLoading } = useGetCurrentSessionQuery()
  if (isLoading) return <p>Checking your session…</p>
  if (session?.user.role !== 'ops') {
    return (
      <p>
        {subject} needs the ops user. <Link to="/sign-in">Sign in as Northwoods Ops.</Link>
      </p>
    )
  }
  return <>{children}</>
}
