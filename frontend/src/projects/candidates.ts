import type { Candidate } from '../api'

export const partOf = ({ existing, newPart }: Candidate) => (existing ?? newPart)!

/** The same for two candidates that are the same part. */
export const keyOf = ({ existing, newPart }: Candidate) =>
  existing?.id ?? `new ${newPart?.vendors[0]?.sku ?? newPart?.manufacturerPartNumber}`

export function labelOf(candidate: Candidate) {
  const { manufacturerPartNumber: number, name } = partOf(candidate)
  const label = number && number !== name ? `${number}: ${name}` : name
  return candidate.existing ? label : `${label} (new, from TME)`
}
