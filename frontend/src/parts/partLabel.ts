import type { Part } from '../api'

/** The shortest text that tells a part from similar ones, which often have the same name. */
export const numberOf = (part: Pick<Part, 'name' | 'manufacturerPartNumber'>) => part.manufacturerPartNumber ?? part.name
