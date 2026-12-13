import { useId } from 'react'
import { setPreference, useEffectiveTheme } from './theme'
import styles from './ThemeToggle.module.css'

const RAY_ANGLES = [0, 45, 90, 135, 180, 225, 270, 315]

/**
 * The sun/moon switch in the header. Checked means the dark theme. Until it is first used the
 * theme follows the operating system, and the icon shows whichever theme is in effect.
 */
export function ThemeToggle() {
  const dark = useEffectiveTheme() === 'dark'
  // useId wraps its value in punctuation; keep only characters every browser accepts in url(#id).
  const maskId = `theme-bite-${useId().replace(/[^A-Za-z0-9-]/g, '')}`
  return (
    <button
      type="button"
      role="switch"
      aria-checked={dark}
      aria-label="Dark theme"
      title={dark ? 'Switch to the light theme' : 'Switch to the dark theme'}
      className={styles.button}
      data-mode={dark ? 'dark' : 'light'}
      onClick={() => setPreference(dark ? 'light' : 'dark')}
    >
      <svg className={styles.icon} viewBox="0 0 24 24" aria-hidden="true" focusable="false">
        <mask id={maskId}>
          <rect width="24" height="24" fill="#fff" />
          <circle className={styles.bite} cx="17.5" cy="8" r="7" fill="#000" />
        </mask>
        <g className={styles.orb}>
          <circle className={styles.body} cx="12" cy="12" r="5" mask={`url(#${maskId})`} />
          <g className={styles.rays}>
            {RAY_ANGLES.map((angle) => (
              <line
                key={angle}
                x1="12"
                y1="2.5"
                x2="12"
                y2="5"
                transform={`rotate(${angle} 12 12)`}
              />
            ))}
          </g>
        </g>
        <g className={styles.stars}>
          <circle cx="4.5" cy="5.5" r="1.2" />
          <circle cx="8.5" cy="2.6" r="0.8" />
          <circle cx="2.8" cy="10.5" r="0.6" />
        </g>
      </svg>
    </button>
  )
}
