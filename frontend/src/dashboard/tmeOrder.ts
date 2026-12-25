import type { Part, PartToOrder } from '../api'

const tmeSymbol = (part: Part) =>
  part.vendors.find((vendor) => vendor.vendorName.trim().toUpperCase() === 'TME' && vendor.sku)?.sku

/**
 * Writes what to order in the way that TME's Quick Buy reads it: "symbol;quantity", one part per line, without a
 * header. TME also accepts a comma or a space, but symbols such as "BC847B,215" contain a comma.
 */
export function tmeOrder(toOrder: PartToOrder[]) {
  const lines: string[] = []
  /** Parts that TME can't find, because their TME symbol isn't known. */
  const withoutSymbol: PartToOrder[] = []
  for (const order of toOrder) {
    const symbol = tmeSymbol(order.part)
    if (symbol) lines.push(`${symbol};${order.missing}`)
    else withoutSymbol.push(order)
  }
  return { lines, withoutSymbol }
}
