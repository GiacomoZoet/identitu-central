<template>
  <div class="dashboard">
    <header>
      <h1>Salas — Activity</h1>
      <button @click="signOut">Sign out</button>
    </header>

    <section class="controls">
      <DateRangePicker v-model:from="from" v-model:to="to" />
      <label>Sala
        <select v-model="sala">
          <option value="">All</option>
          <option v-for="s in salas" :key="s" :value="s">{{ s }}</option>
        </select>
      </label>
      <button @click="apply" :disabled="busy">Apply</button>
    </section>

    <p v-if="error" class="error">{{ error }}</p>

    <section>
      <h2>Visitors ({{ visitors.length }})</h2>
      <VisitorsTable :items="visitors" />
    </section>

    <section>
      <h2>Entries ({{ total }})</h2>
      <EntriesTable :items="entries" />
      <div class="pager">
        <button @click="prev" :disabled="page <= 1">Prev</button>
        <span>Page {{ page }}</span>
        <button @click="next" :disabled="page * pageSize >= total">Next</button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { api } from '../api/client'
import { useAuthStore } from '../stores/auth'
import DateRangePicker from '../components/DateRangePicker.vue'
import EntriesTable, { type Entry } from '../components/EntriesTable.vue'
import VisitorsTable, { type Visitor } from '../components/VisitorsTable.vue'

const auth = useAuthStore()
const router = useRouter()

const today = new Date().toISOString().slice(0, 10)
const monthAgo = new Date(Date.now() - 30 * 864e5).toISOString().slice(0, 10)
const from = ref(monthAgo)
const to = ref(today)
const sala = ref('')
const page = ref(1)
const pageSize = 50

const salas = ref<string[]>([])
const entries = ref<Entry[]>([])
const visitors = ref<Visitor[]>([])
const total = ref(0)
const busy = ref(false)
const error = ref('')

function rangeParams() {
  const p = new URLSearchParams({ from: `${from.value}T00:00:00`, to: `${to.value}T23:59:59` })
  if (sala.value) p.set('sala', sala.value)
  return p
}

async function load() {
  busy.value = true
  error.value = ''
  try {
    const ep = rangeParams()
    ep.set('page', String(page.value))
    ep.set('pageSize', String(pageSize))
    const [eRes, vRes] = await Promise.all([
      api(`/api/stats/entries?${ep}`),
      api(`/api/stats/visitors?${rangeParams()}`),
    ])
    if (!eRes.ok || !vRes.ok) { error.value = 'Failed to load stats.'; return }
    const ePage = await eRes.json()
    entries.value = ePage.items
    total.value = ePage.total
    visitors.value = await vRes.json()
  } finally {
    busy.value = false
  }
}

async function loadSalas() {
  const res = await api('/api/stats/salas')
  if (res.ok) salas.value = await res.json()
}

function apply() { page.value = 1; load() }
function next() { page.value++; load() }
function prev() { if (page.value > 1) { page.value--; load() } }
function signOut() { auth.logout(); router.push({ name: 'login' }) }

onMounted(() => { loadSalas(); load() })
</script>

<style scoped>
.dashboard { max-width: 960px; margin: 2rem auto; display: grid; gap: 1.5rem; }
header { display: flex; justify-content: space-between; align-items: center; }
.controls { display: flex; gap: 1rem; align-items: end; flex-wrap: wrap; }
table { width: 100%; border-collapse: collapse; }
th, td { border-bottom: 1px solid #ddd; padding: 0.4rem 0.6rem; text-align: left; }
.pager { display: flex; gap: 0.75rem; align-items: center; margin-top: 0.5rem; }
.error { color: #b00020; }
</style>
