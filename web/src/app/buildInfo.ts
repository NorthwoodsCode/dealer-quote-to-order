/** The footer's build line: `Build <commit> · <date>`, or `Local build` when neither is known. */
export function describeBuild(commit: string | undefined, date: string | undefined): string {
  const parts = [commit, date].filter((part): part is string => Boolean(part))
  return parts.length === 0 ? 'Local build' : `Build ${parts.join(' · ')}`
}
