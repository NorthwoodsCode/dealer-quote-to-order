import type { Session, SessionOption } from '../../api/storefrontApi'
import type { BackendResponse } from '../Backend'
import { forbidden, invalidField, notFound, unauthorized } from './problems'
import { findCustomer, seed, type SeedCustomer, type SeedUser } from './seed'
import { keys, readJson, writeJson, type LocalContext } from './storage'

const MAX_EMAIL_LENGTH = 254

/** The signed-in demo user, or undefined. */
export function currentUser(ctx: LocalContext): SeedUser | undefined {
  const stored = readJson<{ email?: string }>(ctx.store, keys.session)
  return seed.users.find((user) => user.email === stored?.email)
}

/** The signed-in demo user; 401 when nobody is signed in. */
export function requireUser(ctx: LocalContext): SeedUser {
  const user = currentUser(ctx)
  if (!user) throw unauthorized()
  return user
}

/** The signed-in user's customer; 403 for a user without one. */
export function requireCustomer(ctx: LocalContext, detail: string): SeedCustomer {
  const user = requireUser(ctx)
  const customer = user.customerId ? findCustomer(user.customerId) : undefined
  if (!customer) throw forbidden(detail)
  return customer
}

function present(user: SeedUser): Session {
  const session: Session = {
    user: { email: user.email, displayName: user.displayName, role: user.role },
  }
  const customer = user.customerId ? findCustomer(user.customerId) : undefined
  if (customer) {
    const shipTo = customer.shipTos.find((candidate) => candidate.isDefault)
    session.customer = { id: customer.id, name: customer.name }
    if (shipTo) session.shipTo = { id: shipTo.id, name: shipTo.name }
  }
  return session
}

/** `GET sessions/options`. */
export function getOptions(): BackendResponse {
  const options: SessionOption[] = [...seed.users]
    .sort((a, b) => (a.role < b.role ? -1 : a.role > b.role ? 1 : a.email < b.email ? -1 : 1))
    .map((user) => {
      const option: SessionOption = {
        email: user.email,
        displayName: user.displayName,
        role: user.role,
      }
      const customer = user.customerId ? findCustomer(user.customerId) : undefined
      if (customer) {
        option.customerId = customer.id
        option.customerName = customer.name
      }
      return option
    })
  return { status: 200, body: options }
}

/** `POST sessions`. */
export function createSession(ctx: LocalContext, body: unknown): BackendResponse {
  const raw = (body as { email?: unknown } | undefined)?.email
  const email = typeof raw === 'string' ? raw.trim() : ''
  if (email.length === 0) throw invalidField('email', 'Email is required.')
  if (email.length > MAX_EMAIL_LENGTH || !email.includes('@')) {
    throw invalidField('email', 'Email must be a valid address.')
  }
  const user = seed.users.find((candidate) => candidate.email === email)
  if (!user) {
    throw notFound(
      `'${email}' is not one of the demo users. Use GET /api/v1/sessions/options to list them.`,
      'No seeded user has that email',
    )
  }
  writeJson(ctx.store, keys.session, { email: user.email })
  return { status: 201, body: present(user) }
}

/** `GET sessions/current`. */
export function getCurrent(ctx: LocalContext): BackendResponse {
  return { status: 200, body: present(requireUser(ctx)) }
}

/** `DELETE sessions/current`. */
export function deleteCurrent(ctx: LocalContext): BackendResponse {
  ctx.store.removeItem(keys.session)
  return { status: 204 }
}
