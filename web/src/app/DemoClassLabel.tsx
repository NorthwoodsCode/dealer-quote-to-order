import type { DemoClass } from './demoClass'
import styles from './DemoClassLabel.module.css'

export function DemoClassLabel({ demoClass }: { demoClass: DemoClass }) {
  if (demoClass === 'simulated') {
    return <p className={styles.simulated}>Simulated</p>
  }
  if (demoClass === 'concept') {
    return <p className={styles.concept}>Concept: not implemented</p>
  }
  return null
}
