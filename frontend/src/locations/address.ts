/** The page of a location. The name is in the query, because the server takes a path with a dot for a file. */
export const locationPath = (name: string) => `/location?${new URLSearchParams({ name })}`

/**
 * The location that a scanned text belongs to, or null if it isn't one of the app's labels.
 * The host doesn't matter, so that labels still work after the app moves.
 */
export function locationIn(text: string): string | null {
  if (!URL.canParse(text)) return null
  const { protocol, pathname, searchParams } = new URL(text)
  if (!/^https?:$/.test(protocol) || pathname !== '/location') return null
  return searchParams.get('name')?.trim() || null
}
