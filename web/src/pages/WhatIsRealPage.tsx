import { Link } from 'react-router'
import { isPreview } from '../backend'
import type { DemoClass } from '../app/demoClass'
import { screens } from '../app/screens'
import shared from '../components/Shared.module.css'

export const demoClass: DemoClass = 'real'

/** The EDI lane's parts and what each one is, the same in both builds. */
const EDI_PARTS: { name: string; demoClass: DemoClass }[] = [
  {
    name: 'X12 parser, envelope validation and writers (850, 997, 855, 856, 810)',
    demoClass: 'real',
  },
  { name: 'Trading partner profiles and item cross-references', demoClass: 'real' },
  { name: 'Price variance guard and variance report', demoClass: 'real' },
  { name: 'The trading partner and its 850 purchase orders', demoClass: 'simulated' },
]

/**
 * The agent lane's parts: the class in the full build and in the preview, which has no Api and so
 * none of the agent tools.
 */
const AGENT_PARTS: { name: string; full: DemoClass; preview: DemoClass }[] = [
  {
    name: 'Tool layer with guardrails (customer scoping, caps, rate limit, kill switch) and audit log',
    full: 'real',
    preview: 'concept',
  },
  { name: 'Per-dealer demo tokens', full: 'real', preview: 'concept' },
  { name: 'MCP server over stdio', full: 'real', preview: 'concept' },
  { name: 'WebMCP tool registration in this storefront', full: 'real', preview: 'concept' },
  { name: 'Replay runner', full: 'real', preview: 'concept' },
  {
    name: 'The model: no model runs in the demo; a live model needs an external MCP client',
    full: 'simulated',
    preview: 'concept',
  },
  {
    name: 'The recorded transcripts (authored by hand, shown with the Replay badge)',
    full: 'simulated',
    preview: 'concept',
  },
]

const CLASS_LABEL: Record<DemoClass, string> = {
  real: 'Real',
  simulated: 'Simulated',
  concept: 'Concept',
}

/** Lists every screen with its class for the mode of this build, so nothing simulated passes for real. */
export function WhatIsRealPage({ preview = isPreview }: { preview?: boolean }) {
  return (
    <>
      <h1>What is real</h1>
      <p>
        {preview
          ? 'This is the preview build. It runs entirely in your browser with the same catalog and the same configurator and pricing rules as the full version. The ERP, the order queue, the order handler chain and the agent tools are not part of it, so sign-in, the health card, checkout and orders are simulated.'
          : 'This is the full build. The storefront talks to the Api and the ERP mock on this machine.'}
      </p>
      <table className={shared.table} data-tour="screens">
        <thead>
          <tr>
            <th scope="col">Screen</th>
            <th scope="col">Class</th>
          </tr>
        </thead>
        <tbody>
          {screens.map((screen) => (
            <tr key={screen.path}>
              <td>
                {screen.path.includes(':') ? (
                  screen.name
                ) : (
                  <Link to={screen.path}>{screen.name}</Link>
                )}
              </td>
              <td>{CLASS_LABEL[preview ? screen.preview : screen.full]}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <h2>EDI lane</h2>
      <table className={shared.table} aria-label="EDI lane">
        <thead>
          <tr>
            <th scope="col">Part</th>
            <th scope="col">Class</th>
          </tr>
        </thead>
        <tbody>
          {EDI_PARTS.map((part) => (
            <tr key={part.name}>
              <td>{part.name}</td>
              <td>{CLASS_LABEL[part.demoClass]}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <h2>Agent lane</h2>
      <table className={shared.table} aria-label="Agent lane">
        <thead>
          <tr>
            <th scope="col">Part</th>
            <th scope="col">Class</th>
          </tr>
        </thead>
        <tbody>
          {AGENT_PARTS.map((part) => (
            <tr key={part.name}>
              <td>{part.name}</td>
              <td>{CLASS_LABEL[preview ? part.preview : part.full]}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}
