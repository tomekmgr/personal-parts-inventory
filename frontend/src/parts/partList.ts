export interface ListedPart {
  number: string
  /** Null when the line has no quantity. */
  quantity: number | null
}

/**
 * Reads a pasted list: one part number per line, optionally followed by a quantity.
 * A comma alone doesn't separate them, because numbers such as "BC847B,215" contain one.
 */
export function readPartList(text: string): ListedPart[] {
  const parts = new Map<string, ListedPart>()
  for (const line of text.split('\n')) {
    const [, number, quantity] = /^\s*(\S.*?)(?:(?:\s*;\s*|,?\s+)(\d+))?[\s;,]*$/.exec(line) ?? []
    if (!number) continue
    const amount = quantity === undefined ? null : Number(quantity)
    const known = parts.get(number.toUpperCase())
    if (!known) parts.set(number.toUpperCase(), { number, quantity: amount })
    // The same part on two lines is one part with both quantities.
    else if (amount !== null) known.quantity = (known.quantity ?? 0) + amount
  }
  return [...parts.values()]
}
