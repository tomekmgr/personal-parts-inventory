<script setup lang="ts">
import { RotateCwIcon } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { getBalance, messagesOf, type Balance, type Cost, type SalesResult } from '../api'
import { costText } from '../cost'

const balance = ref<Balance | null>(null)
const errors = ref<string[]>([])
/** Null for all years together. */
const year = ref<number | null>(null)

const chosen = computed(() => balance.value?.years.find((item) => item.year === year.value))
const period = computed(() => chosen.value?.total ?? balance.value!.allTime)
/** The months of the chosen year, or else the years. */
const rows = computed(() =>
  chosen.value
    ? chosen.value.months.map(({ month, total }) => ({
        name: new Date(chosen.value!.year, month - 1).toLocaleDateString('en', { month: 'long' }),
        total,
      }))
    : balance.value!.years.map((item) => ({ name: String(item.year), total: item.total })),
)

type Money = Cost['totals']
const textOf = (totals: Money) => costText({ totals, isEstimated: false }) || '0'
/** With a minus in front, because it lowers the result above it. */
const minus = (totals: Money) => textOf(totals.map(({ amount, currency }) => ({ amount: amount && -amount, currency })))
const isMinus = (totals: Money) => totals.some((total) => total.amount < 0)
const count = (amount: number) => `${amount.toLocaleString()} ${amount === 1 ? 'board' : 'boards'}`

/** A board without a known price can only make the profit smaller. */
function profitText({ profit, cost, losses }: SalesResult) {
  const about = cost.withoutPrice || losses.withoutPrice ? 'at most ' : cost.isEstimated || losses.isEstimated ? 'about ' : ''
  return `${about}${textOf(profit)}`
}
/** What isn't known can only make the value higher. */
const valueText = (cost: Cost) => (cost.withoutPrice ? `at least ${textOf(cost.totals)}` : costText(cost) || '0')

async function load() {
  try {
    balance.value = await getBalance()
    year.value = balance.value.years[0]?.year ?? null
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}
onMounted(load)
</script>

<template>
  <h1>Balance</h1>
  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>
  <p v-else-if="!balance" class="muted">Loading the balance…</p>

  <template v-else>
    <div v-if="balance.years.length" class="year">
      <label>
        Year
        <select v-model="year">
          <option :value="null">All years</option>
          <option v-for="item in balance.years" :key="item.year" :value="item.year">{{ item.year }}</option>
        </select>
      </label>
    </div>

    <div class="cards">
      <section class="card" aria-labelledby="money-title">
        <h2 id="money-title">Money</h2>
        <p class="big" :class="{ out: isMinus(period.money) }">{{ textOf(period.money) }}</p>
        <dl>
          <dt><RouterLink to="/sales">Buyers paid</RouterLink></dt>
          <dd>{{ textOf(period.sales.income) }}</dd>
          <dt>Commission, shipping</dt>
          <dd>{{ minus(period.sales.fees) }}</dd>
          <dt><RouterLink to="/spending">You spent</RouterLink></dt>
          <dd>{{ minus(period.spent) }}</dd>
        </dl>
        <p class="muted">Everything that came in and went out, also for parts that you didn't use yet.</p>
      </section>

      <section class="card" aria-labelledby="profit-title">
        <h2 id="profit-title">Profit on sales</h2>
        <p class="big" :class="{ out: isMinus(period.sales.profit) }">{{ profitText(period.sales) }}</p>
        <dl>
          <dt>Buyers paid for {{ count(period.sales.boards) }}</dt>
          <dd>{{ textOf(period.sales.income) }}</dd>
          <dt>Commission, shipping</dt>
          <dd>{{ minus(period.sales.fees) }}</dd>
          <dt>Cost of those boards</dt>
          <dd>{{ minus(period.sales.cost.totals) }}</dd>
          <dt>Lost: {{ count(period.sales.lost) }}</dt>
          <dd>{{ minus(period.sales.losses.totals) }}</dd>
        </dl>
        <p class="muted">
          Lost boards were set aside, given away or broken.
          <template v-if="period.sales.ownUse.totals.length">
            Boards for your own use, {{ costText(period.sales.ownUse) }}, don't count here.
          </template>
        </p>
      </section>

      <section class="card" aria-labelledby="shelf-title">
        <h2 id="shelf-title">On the shelf today</h2>
        <p class="big">{{ valueText(balance.shelf.total) }}</p>
        <dl>
          <dt><RouterLink to="/parts">Parts</RouterLink></dt>
          <dd>{{ valueText(balance.shelf.parts) }}</dd>
          <dt><RouterLink to="/assembly">Unfinished boards</RouterLink></dt>
          <dd>{{ valueText(balance.shelf.building) }}</dd>
          <dt><RouterLink to="/finished">Finished boards</RouterLink></dt>
          <dd>{{ valueText(balance.shelf.finished) }}</dd>
        </dl>
        <p class="muted">
          What the things you have now cost, not what they sell for.
          <template v-if="balance.shelf.parts.withoutPrice">
            {{ balance.shelf.parts.withoutPrice.toLocaleString() }}
            {{ balance.shelf.parts.withoutPrice === 1 ? 'part has' : 'parts have' }} no price yet. Add it on
            <RouterLink to="/parts/prices">Prices</RouterLink>.
          </template>
        </p>
      </section>
    </div>

    <template v-if="balance.years.length">
      <h2>{{ chosen ? `${chosen.year} by month` : 'By year' }}</h2>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">{{ chosen ? 'Month' : 'Year' }}</th>
            <th scope="col" class="number">Buyers paid</th>
            <th scope="col" class="number">You spent</th>
            <th scope="col" class="number">Money</th>
            <th scope="col" class="number">Profit on sales</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in rows" :key="row.name">
            <td>
              <strong>{{ row.name }}</strong>
            </td>
            <td data-label="Buyers paid" class="number">
              {{ textOf(row.total.sales.income) }}
              <span v-if="row.total.sales.fees.length" class="more">
                Commission, shipping {{ minus(row.total.sales.fees) }}
              </span>
            </td>
            <td data-label="You spent" class="number">{{ textOf(row.total.spent) }}</td>
            <td data-label="Money" class="number" :class="{ out: isMinus(row.total.money) }">
              {{ textOf(row.total.money) }}
            </td>
            <td data-label="Profit on sales" class="number" :class="{ out: isMinus(row.total.sales.profit) }">
              {{ profitText(row.total.sales) }}
            </td>
          </tr>
        </tbody>
      </table>
    </template>
    <p v-else class="empty">Nothing bought or sold yet.</p>

    <template v-if="period.projects.length">
      <h2>{{ chosen ? `${chosen.year} by project` : 'By project' }}</h2>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Project</th>
            <th scope="col" class="number">Sold</th>
            <th scope="col" class="number">Buyers paid</th>
            <th scope="col" class="number">Cost of sold boards</th>
            <th scope="col" class="number">Lost</th>
            <th scope="col" class="number">Profit on sales</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="project in period.projects" :key="project.id ?? project.name">
            <td>
              <RouterLink v-if="project.id" :to="`/projects/${project.id}`">{{ project.name }}</RouterLink>
              <strong v-else>{{ project.name }}</strong>
            </td>
            <td data-label="Sold" class="number">{{ count(project.sales.boards) }}</td>
            <td data-label="Buyers paid" class="number">
              {{ textOf(project.sales.income) }}
              <span v-if="project.sales.fees.length" class="more">
                Commission, shipping {{ minus(project.sales.fees) }}
              </span>
            </td>
            <td data-label="Cost of sold boards" class="number">{{ costText(project.sales.cost) || '0' }}</td>
            <td data-label="Lost" class="number">
              {{ count(project.sales.lost) }}
              <span v-if="project.sales.losses.totals.length" class="more">{{ costText(project.sales.losses) }}</span>
            </td>
            <td data-label="Profit on sales" class="number" :class="{ out: isMinus(project.sales.profit) }">
              {{ profitText(project.sales) }}
            </td>
          </tr>
        </tbody>
      </table>
    </template>
  </template>
</template>
