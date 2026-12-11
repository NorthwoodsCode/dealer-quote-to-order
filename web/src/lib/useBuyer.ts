import { useGetCurrentSessionQuery } from '../api/storefrontApi'

/** The signed-in buyer's session, if any. Ops users have no customer and cannot price or buy. */
export function useBuyer() {
  const { data: session, isLoading } = useGetCurrentSessionQuery()
  const buyer = session?.customer ? session : undefined
  return { session: buyer, signedIn: Boolean(buyer), isLoading }
}
