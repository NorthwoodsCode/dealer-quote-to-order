import { useNavigate } from 'react-router'
import {
  describeProblem,
  useCreateSessionMutation,
  useGetSessionOptionsQuery,
} from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import styles from './SignInPage.module.css'

export const demoClass: DemoClass = 'real'

export function SignInPage() {
  const navigate = useNavigate()
  const { data: options, isLoading, error } = useGetSessionOptionsQuery()
  const [createSession, { isLoading: signingIn, error: signInError }] = useCreateSessionMutation()

  async function signIn(email: string) {
    const result = await createSession({ email })
    if ('data' in result) await navigate('/')
  }

  return (
    <>
      <h1>Sign in as…</h1>
      <p>No passwords exist in this demo. Pick a seeded user.</p>
      {isLoading && <p>Loading users…</p>}
      {error && <p role="alert">{describeProblem(error)}</p>}
      {signInError && <p role="alert">{describeProblem(signInError)}</p>}
      <ul className={styles.list}>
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
