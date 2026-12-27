import type { Part } from '../api'

type Itemized = Pick<Part, 'packSize' | 'unit'>

/** Such as "74 pins", or "74" for a part that isn't itemized. */
export const amountText = (amount: number, part: Itemized) =>
  [amount.toLocaleString(), part.unit].filter(Boolean).join(' ')

/** What is there, as whole ones and what is left of the one that was started. */
export const wholeAndOpen = ({ quantityInStock, packSize }: Pick<Part, 'quantityInStock' | 'packSize'>) => ({
  whole: Math.floor(quantityInStock / packSize),
  open: quantityInStock % packSize,
})

/** Whether the pieces can be cut in this order. A rest that is too short for the next piece can't be used. */
export function isEnough(part: Pick<Part, 'quantityInStock' | 'packSize'>, cuts: { each: number; count: number }[]) {
  const { packSize } = part
  let { whole, open } = wholeAndOpen(part)
  for (const { each, count } of cuts) {
    const fromOpen = Math.min(count, Math.floor(open / each))
    open -= fromOpen * each
    const left = count - fromOpen
    if (!left) continue
    const perWhole = Math.floor(packSize / each)
    const started = Math.ceil(left / perWhole)
    whole -= started
    open = Math.max(open, packSize - (left - (started - 1) * perWhole) * each)
  }
  return whole >= 0
}
