import type {
  EdiFixture,
  EdiPartner,
  EdiPlaygroundRequest,
  EdiPlaygroundResult,
} from '../../api/storefrontApi'
import type { PreviewRuntime } from '../../preview/wasm'
import type { BackendResponse } from '../Backend'
import { invalid, notFound } from './problems'
import { acknowledgeInRuntime } from './rules'

const PARTNER_ID_MAX = 32
const CONTENT_MAX = 65536

// The partner profiles, cross-references and sample 850s are the repository's own `edi` files,
// bundled as text, so a partner added there shows up in the preview with no code change.
const profileFiles = import.meta.glob<string>('@edi/partners/*.json', {
  query: '?raw',
  import: 'default',
  eager: true,
})
const itemFiles = import.meta.glob<string>('@edi/partners/*.csv', {
  query: '?raw',
  import: 'default',
  eager: true,
})
const fixtureFiles = import.meta.glob<string>('@edi/fixtures/*.850.edi', {
  query: '?raw',
  import: 'default',
  eager: true,
})
const manifestFiles = import.meta.glob<string>('@edi/fixtures/fixtures.json', {
  query: '?raw',
  import: 'default',
  eager: true,
})

interface Profile {
  id: string
  name: string
  customerId: string
  version: string
  interchange: { partnerQualifier: string; partnerId: string }
  itemCrossReference: string
  priceTolerancePercent: number
  priceVarianceAction: EdiPartner['priceVarianceAction']
  shipNotice: { gs1CompanyPrefix: string }
}

interface ManifestEntry {
  name: string
  partnerId: string
  scenario: EdiFixture['scenario']
  title: string
  file: string
}

interface BundledPartner {
  summary: EdiPartner
  profileText: string
  itemsText: string
}

function fileName(path: string): string {
  return path.slice(path.lastIndexOf('/') + 1)
}

function byFileName(files: Record<string, string>): Map<string, string> {
  return new Map(Object.entries(files).map(([path, text]) => [fileName(path), text]))
}

function loadPartners(): BundledPartner[] {
  const items = byFileName(itemFiles)
  return Object.values(profileFiles)
    .map((profileText) => {
      const profile = JSON.parse(profileText) as Profile
      return {
        profileText,
        itemsText: items.get(profile.itemCrossReference) ?? '',
        summary: {
          id: profile.id,
          name: profile.name,
          customerId: profile.customerId,
          version: profile.version,
          interchangeQualifier: profile.interchange.partnerQualifier,
          interchangeId: profile.interchange.partnerId,
          priceTolerancePercent: profile.priceTolerancePercent,
          priceVarianceAction: profile.priceVarianceAction,
          gs1CompanyPrefix: profile.shipNotice.gs1CompanyPrefix,
        },
      }
    })
    .sort((a, b) => a.summary.id.localeCompare(b.summary.id))
}

function loadFixtures(): EdiFixture[] {
  const files = byFileName(fixtureFiles)
  const manifest = JSON.parse(Object.values(manifestFiles)[0] ?? '[]') as ManifestEntry[]
  return manifest.map((entry) => ({
    name: entry.name,
    partnerId: entry.partnerId,
    scenario: entry.scenario,
    title: entry.title,
    content: files.get(entry.file) ?? '',
  }))
}

const partners = loadPartners()
const fixtures = loadFixtures()

/** `GET edi/partners`. */
export function listPartners(): BackendResponse {
  return { status: 200, body: partners.map((partner) => partner.summary) }
}

/** `GET edi/fixtures`. */
export function listFixtures(): BackendResponse {
  return { status: 200, body: fixtures }
}

/**
 * Parses an 850 and builds the 997 and 855 in the C# rules, from the bundled profile and
 * cross-reference of the partner.
 * @throws A problem for a missing field, an unknown partner or a failure inside the rules.
 */
export async function runPlayground(
  loadRuntime: () => Promise<PreviewRuntime>,
  request: Partial<EdiPlaygroundRequest> | undefined,
  asOf: string,
): Promise<EdiPlaygroundResult> {
  const errors: Record<string, string[]> = {}
  const { partnerId, content } = request ?? {}
  if (typeof partnerId !== 'string' || partnerId === '' || partnerId.length > PARTNER_ID_MAX) {
    errors.partnerId = [`partnerId is required and at most ${PARTNER_ID_MAX} characters.`]
  }
  if (typeof content !== 'string' || content === '' || content.length > CONTENT_MAX) {
    errors.content = [`content is required and at most ${CONTENT_MAX} characters.`]
  }
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const partner = partners.find((candidate) => candidate.summary.id === partnerId)
  if (!partner) throw notFound(`No trading partner '${partnerId}'.`, 'Unknown partner')
  return acknowledgeInRuntime(loadRuntime, {
    partnerId: partner.summary.id,
    content: content as string,
    profile: partner.profileText,
    items: partner.itemsText,
    asOf,
  })
}
