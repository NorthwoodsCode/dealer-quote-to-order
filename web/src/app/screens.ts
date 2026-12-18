import type { DemoClass } from './demoClass'

/** One screen and the class it carries in each build mode. */
export interface Screen {
  name: string
  path: string
  full: DemoClass
  preview: DemoClass
}

/**
 * Every screen with its class per mode. `preview.test.tsx` checks the column of the current mode
 * against the `demoClass` each route declares, so the two cannot disagree.
 */
export const screens: Screen[] = [
  { name: 'Home', path: '/', full: 'real', preview: 'simulated' },
  { name: 'Products', path: '/products', full: 'real', preview: 'real' },
  { name: 'Product detail', path: '/products/:id', full: 'real', preview: 'real' },
  { name: 'Configure a door', path: '/configure/:model', full: 'real', preview: 'real' },
  { name: 'Cart', path: '/cart', full: 'real', preview: 'simulated' },
  { name: 'Orders', path: '/orders', full: 'real', preview: 'simulated' },
  { name: 'Order', path: '/orders/:webOrderNumber', full: 'real', preview: 'simulated' },
  { name: 'Ops console', path: '/ops', full: 'real', preview: 'simulated' },
  { name: 'EDI playground', path: '/edi/playground', full: 'real', preview: 'real' },
  { name: 'EDI documents', path: '/ops/edi', full: 'real', preview: 'simulated' },
  { name: 'EDI document', path: '/ops/edi/:id', full: 'real', preview: 'simulated' },
  { name: 'Sign in', path: '/sign-in', full: 'real', preview: 'simulated' },
  { name: 'What is real', path: '/what-is-real', full: 'real', preview: 'real' },
  { name: 'Quote outcomes', path: '/insights/quote-outcomes', full: 'concept', preview: 'concept' },
]
