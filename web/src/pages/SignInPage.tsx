import { useLocation, useNavigate } from 'react-router'
import { useCreateSessionMutation, useGetSessionOptionsQuery } from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { keepTour } from '../tour/steps'
import styles from './SignInPage.module.css'

export const demoClass: DemoClass = 'real'

export function SignInPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const { data: options, isLoading, error } = useGetSessionOptionsQuery()
  const [createSession, { isLoading: signingIn, error: signInError }] = useCreateSessionMutation()

  async function signIn(email: string) {
    const result = await createSession({ email })
    if ('data' in result) await navigate({ pathname: '/', search: keepTour(location.search) })
  }

  return (
    <>
      <h1>Sign in as…</h1>
      <p>No passwords exist in this demo. Pick a seeded user.</p>
      {isLoading && <p>Loading users…</p>}
      {error && <ErrorPanel error={error} />}
      {signInError && <ErrorPanel error={signInError} />}
      <ul className={styles.list} data-tour="sign-in">
        {options?.map((option) => (
          <li key={option.email}>
            <button
              type="button"
              className={styles.option}
              disabled={signingIn}
              onClick={() => void signIn(option.email)}
            >
              <strong>{option.displayName}</strong>
              <span>{option.role}</span>
              {option.customerName && <span>{option.customerName}</span>}
            </button>
          </li>
        ))}
      </ul>
    </>
  )
}
