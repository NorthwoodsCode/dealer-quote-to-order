import { setPreference, useThemePreference, type ThemePreference } from './theme'
import styles from './ThemeToggle.module.css'

const OPTIONS: ReadonlyArray<{ value: ThemePreference; label: string }> = [
  { value: 'system', label: 'System' },
  { value: 'light', label: 'Light' },
  { value: 'dark', label: 'Dark' },
]

export function ThemeToggle() {
  const [preference] = useThemePreference()
  return (
    <label className={styles.toggle}>
      Theme
      <select
        className={styles.select}
        value={preference}
        onChange={(event) => setPreference(event.target.value as ThemePreference)}
      >
        {OPTIONS.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </select>
    </label>
  )
}
