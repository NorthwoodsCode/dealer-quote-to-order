import type { ChaosSettings } from '../api/storefrontApi'
import { CHAOS_OFF } from './ChaosSettingsText'
import styles from './ChaosPresets.module.css'

const PRESETS: { label: string; settings: ChaosSettings }[] = [
  { label: 'Preset: ERP slow', settings: { ...CHAOS_OFF, latencyMs: 3000 } },
  { label: 'Preset: ERP down', settings: { ...CHAOS_OFF, down: true } },
  { label: 'Preset: lose the ERP response', settings: { ...CHAOS_OFF, timeoutAfterCommit: true } },
  { label: 'Preset: clear chaos', settings: CHAOS_OFF },
]

/** One-click fault scenarios for the demo; each sends every field so nothing is left over. */
export function ChaosPresets({
  busy,
  onApply,
}: {
  busy: boolean
  onApply: (settings: ChaosSettings) => void
}) {
  return (
    <div role="group" aria-label="Chaos presets" className={styles.presets}>
      {PRESETS.map((preset) => (
        <button
          key={preset.label}
          type="button"
          disabled={busy}
          onClick={() => onApply(preset.settings)}
        >
          {preset.label}
        </button>
      ))}
    </div>
  )
}
