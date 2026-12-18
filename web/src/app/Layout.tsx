import { useWebMcpTools } from '../agent/webmcp'
import { Link, NavLink, Outlet, useMatches } from 'react-router'
import {
  useDeleteSessionMutation,
  useGetCurrentCartQuery,
  useGetCurrentSessionQuery,
} from '../api/storefrontApi'
import type { DemoClass } from './demoClass'
import { DemoClassLabel } from './DemoClassLabel'
import { isPreview } from '../backend'
import { useBuyer } from '../lib/useBuyer'
import { describeBuild } from './buildInfo'
import { PreviewBanner } from './PreviewBanner'
import { ThemeToggle } from './ThemeToggle'
import { Tour } from '../tour/Tour'
import { TourLink } from '../tour/TourLink'
import styles from './Layout.module.css'

function useMatchedDemoClass(): DemoClass {
  const matches = useMatches()
  for (const match of [...matches].reverse()) {
    const handle = match.handle as { demoClass?: DemoClass } | undefined
    if (handle?.demoClass) return handle.demoClass
  }
  return 'real'
}

function SessionArea() {
  const { data: session, isLoading } = useGetCurrentSessionQuery()
  const [signOut, { isLoading: signingOut }] = useDeleteSessionMutation()

  if (isLoading) return <span className={styles.session}>Checking session…</span>
  if (!session) {
    return (
      <Link className={styles.session} to="/sign-in">
        Sign in as…
      </Link>
    )
  }
  return (
    <div className={styles.session} data-tour="session">
      <span>
        Signed in as {session.user.displayName} ({session.user.role})
        {session.customer ? ` – ${session.customer.name}` : ''}
      </span>
      <button type="button" onClick={() => void signOut()} disabled={signingOut}>
        Sign out
      </button>
    </div>
  )
}

function CartLink() {
  const { signedIn } = useBuyer()
  const { data: cart } = useGetCurrentCartQuery(undefined, { skip: !signedIn })
  const count = cart?.lines.length ?? 0
  return (
    <NavLink to="/cart">
      Cart
      {count > 0 && (
        <span className={styles.count} aria-label={`${count} lines in cart`}>
          {count}
        </span>
      )}
    </NavLink>
  )
}

export function Layout() {
  const demoClass = useMatchedDemoClass()
  useWebMcpTools()
  return (
    <div className={styles.shell}>
      {isPreview && <PreviewBanner />}
      <header className={styles.header}>
        <Link to="/" className={styles.brand}>
          Northwoods Demo Supply
        </Link>
        <p className={styles.badge} role="status">
          Demo: fictional company and data
        </p>
        <nav aria-label="Main" className={styles.nav}>
          <NavLink to="/" end>
            Home
          </NavLink>
          <NavLink to="/products">Products</NavLink>
          <NavLink to="/configure/entry-door">Configure a door</NavLink>
          <CartLink />
          <NavLink to="/orders">Orders</NavLink>
          <NavLink to="/edi/playground">EDI</NavLink>
          <NavLink to="/ops">Ops</NavLink>
          <NavLink to="/insights/quote-outcomes">Insights</NavLink>
          <NavLink to="/sign-in">Sign in</NavLink>
          <NavLink to="/what-is-real">What is real</NavLink>
        </nav>
        <SessionArea />
        {isPreview && <TourLink className={styles.tourLink} />}
        <ThemeToggle />
      </header>
      <main className={styles.main}>
        <DemoClassLabel demoClass={demoClass} />
        <Outlet />
      </main>
      <footer className={styles.footer}>
        <p className={styles.footerLine}>
          Northwoods Demo Supply is a fictional company. All data is synthetic.
        </p>
        {isPreview && (
          <p className={styles.footerLine}>
            On GitHub Pages, Umami counts views and simulated orders without cookies. Order details
            stay in this browser.
          </p>
        )}
        <p className={styles.footerLine}>
          {describeBuild(import.meta.env.VITE_COMMIT, import.meta.env.VITE_BUILD_DATE)}
        </p>
      </footer>
      {isPreview && <Tour />}
    </div>
  )
}
