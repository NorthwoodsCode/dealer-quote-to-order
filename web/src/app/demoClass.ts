export type DemoClass = 'real' | 'simulated' | 'concept'

/**
 * The class a screen carries in a build. Screens that are real against the Api become
 * simulated in the preview, where the sign-in picker, the health card, checkout and the orders
 * are stand-ins.
 */
export function simulatedInPreview(demoClass: DemoClass, preview: boolean): DemoClass {
  return preview && demoClass === 'real' ? 'simulated' : demoClass
}
