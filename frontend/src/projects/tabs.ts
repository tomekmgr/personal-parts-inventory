/** The tabs on the page of a project. Their names are in links, such as /projects/1?tab=costs. */
export const projectTabs = { parts: 'Parts', costs: 'Costs and price', phases: 'Phases' }
export type ProjectTab = keyof typeof projectTabs
